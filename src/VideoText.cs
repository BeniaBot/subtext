using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace SubtitleStudio
{
    /// <summary>**״רק כשיש טקסט בווידאו״** (0.8.52; בקשה של ״טופ״ מ-0.8.31: ״אם יש טקסט מתחת אז לפעמים לא רואים את הכתוביות״ - פס כותרת של ערוץ).
    /// הטשטוש שמתחת לכתוביות נדלק רק כשבאזור שלו יש טקסט שצרוב בווידאו. הזיהוי - `TextLines` (״שורת אותיות״, בלי רשת), בתמונה שהוקטנה
    /// לרוחב 960. **בלי להוריד את מה שדולק תמיד** (שם - לוגו בין כתוביות): כאן טקסט שתמיד שם = טשטוש תמיד. לפני הצריבה (`Find`, שלב ראשון
    /// באותו חלון התקדמות - `FfJob.Before`), ובתצוגה - על הפריים שעל המסך (`FrameHasText`). בנימין: ״עדיף שיהיה חסר טשטוש מאשר שיהיה
    /// טשטוש מיותר״ - בספק, לא.</summary>
    internal static class VideoText
    {
        /// <summary>מבטים בשנייה.</summary>
        public const int Fps = 4;
        /// <summary>הרוחב שבו בודקים (כמו `BurnedSubs.StripW`) - בגודל הזה אות של כתובית היא כמה פיקסלים, וה״קו״ (שני פיקסלים) מתאים.</summary>
        public const int Width = 960;
        /// <summary>כמה פריימים נבדקים יחד (כל אחד בחוט משלו).</summary>
        public const int Batch = 16;

        /// <summary>האזור בתמונה ברוחב `Width` - זוגי ובתוכה; ריק כשקטן מ-16.</summary>
        internal static Rectangle Crop(RectangleF area, int sw, int sh)
        {
            int x = Math.Max(0, (int)Math.Floor(area.X * sw)) & ~1, y = Math.Max(0, (int)Math.Floor(area.Y * sh)) & ~1;
            int r = Math.Min(sw, (int)Math.Ceiling((area.X + area.Width) * sw)), b = Math.Min(sh, (int)Math.Ceiling((area.Y + area.Height) * sh));
            int w = (r - x) & ~1, h = (b - y) & ~1;
            return w < 16 || h < 16 ? Rectangle.Empty : new Rectangle(x, y, w, h);
        }

        /// <summary>האם יש טקסט ב-<paramref name="bgr"/> (תמונה של האזור בלבד, בקנה המידה של `Width`).</summary>
        internal static bool HasText(byte[] bgr, int w, int h)
        {
            return TextLines.Has(bgr, w, h);
        }

        /// <summary>**בתצוגה:** האם באזור של הפריים שעל המסך יש טקסט. הפריים מוקטן/מוגדל לקנה המידה של `Width` לפני הבדיקה.</summary>
        internal static bool FrameHasText(Bitmap frame, RectangleF area)
        {
            if (frame == null || frame.Width < 16 || frame.Height < 16) return false;
            int sh = Math.Max(2, (int)Math.Round(Width * (double)frame.Height / frame.Width) / 2 * 2);
            Rectangle c = Crop(area, Width, sh);
            if (c.IsEmpty) return false;
            try
            {
                using (Bitmap b = new Bitmap(c.Width, c.Height, PixelFormat.Format24bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        g.InterpolationMode = InterpolationMode.Bilinear;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        double k = frame.Width / (double)Width;
                        g.DrawImage(frame, new Rectangle(0, 0, c.Width, c.Height),
                            new RectangleF((float)(c.X * k), (float)(c.Y * k), (float)(c.Width * k), (float)(c.Height * k)), GraphicsUnit.Pixel);
                    }
                    BitmapData d = b.LockBits(new Rectangle(0, 0, c.Width, c.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                    byte[] bgr = new byte[c.Width * c.Height * 3];
                    try
                    {
                        for (int y = 0; y < c.Height; y++)
                            System.Runtime.InteropServices.Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), bgr, y * c.Width * 3, c.Width * 3);
                    }
                    finally { b.UnlockBits(d); }
                    return HasText(bgr, c.Width, c.Height);
                }
            }
            catch { return false; }
        }

        /// <summary>**הזמנים שבהם יש טקסט באזור**, מ-<paramref name="fromMs"/> עד <paramref name="toMs"/> (‏0/‏-1 - כל הקובץ), בזמני המקור.
        /// ‏null עם הסבר כשלא הצליח או נעצר (<paramref name="job"/> - העבודה שבה זה רץ: ״ביטול״ שלה הורג את המנוע).</summary>
        internal static List<long[]> Find(string media, MediaInfo mi, RectangleF area, long fromMs, long toMs, Action<double, string> progress, FfJob job, out string error)
        {
            error = null;
            if (mi == null || mi.Width <= 0 || mi.Height <= 0) { error = Lang.T("אין וידאו"); return null; }
            int sh = Math.Max(2, (int)Math.Round(Width * (double)mi.Height / mi.Width) / 2 * 2);
            Rectangle c = Crop(area, Width, sh);
            if (c.IsEmpty) return new List<long[]>();
            long from = Math.Max(0, fromMs), to = toMs > from ? toMs : mi.DurationMs;
            StringBuilder a = new StringBuilder("-hide_banner -nostdin -v quiet");
            if (from > 0) a.Append(" -ss ").Append(Tc.Ff(from));
            a.Append(" -i ").Append(Ff.Q(media));
            if (toMs > from) a.Append(" -t ").Append(Tc.Ff(to - from));
            a.Append(" -an -sn -dn -vf \"fps=").Append(Fps).Append(",scale=").Append(Width).Append(':').Append(sh)
             .Append(",crop=").Append(c.Width).Append(':').Append(c.Height).Append(':').Append(c.X).Append(':').Append(c.Y)
             .Append("\" -f rawvideo -pix_fmt bgr24 pipe:1");
            List<bool> flags = new List<bool>();
            long step = 1000 / Fps;
            int frameBytes = c.Width * c.Height * 3;
            byte[][] bufs = new byte[Batch][];
            for (int i = 0; i < Batch; i++) bufs[i] = new byte[frameBytes];
            bool[] got1 = new bool[Batch];
            int cw = c.Width, ch = c.Height;
            ParallelOptions po = new ParallelOptions();
            po.MaxDegreeOfParallelism = Math.Max(1, Math.Min(6, Environment.ProcessorCount - 1));
            ProcessStartInfo psi = new ProcessStartInfo(Ff.Exe, a.ToString());
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try
            {
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.Start();
                    ChildJob.Add(p);
                    if (job != null) job.Proc = p;
                    p.BeginErrorReadLine();
                    Stream s = p.StandardOutput.BaseStream;
                    try
                    {
                        bool end = false;
                        while (!end)
                        {
                            if (job != null && job.Cancelled) { error = Lang.T("בוטל"); return null; }
                            int have = 0;
                            while (have < Batch)
                            {
                                int got = 0;
                                while (got < frameBytes)
                                {
                                    int n = s.Read(bufs[have], got, frameBytes - got);
                                    if (n <= 0) break;
                                    got += n;
                                }
                                if (got < frameBytes) { end = true; break; }
                                have++;
                            }
                            if (have == 0) break;
                            Parallel.For(0, have, po, delegate (int i) { got1[i] = HasText(bufs[i], cw, ch); });
                            for (int i = 0; i < have; i++) flags.Add(got1[i]);
                            if (progress != null && to > from)
                                progress(Math.Min(1, flags.Count * step / (double)(to - from)),
                                    Lang.F("מחפש טקסט באזור הטשטוש · {0}", Theme.Ltr(Tc.Short(from + flags.Count * step))));
                        }
                    }
                    finally
                    {
                        try { if (!p.HasExited) p.Kill(); }
                        catch { }
                        if (job != null && job.Proc == p) job.Proc = null;
                    }
                }
            }
            catch (Exception ex) { error = ex.Message; return null; }
            if (job != null && job.Cancelled) { error = Lang.T("בוטל"); return null; }
            if (flags.Count == 0) { error = Lang.T("לא נקראו פריימים מהקובץ"); return null; }
            return Spans(flags, from, step);
        }

        /// <summary>מהמבטים לזמנים: טקסט במבט אחד לבד - לא (רעש; כתובית אמיתית נשארת יותר מחצי שנייה), הפסקה של עד שנייה - אותו טקסט
        /// (בלי הבהוב), ומבט אחד לפני ואחרי - ברגע שבין שני מבטים לא ידוע אם הטקסט כבר שם.</summary>
        internal static List<long[]> Spans(List<bool> flags, long from, long step)
        {
            List<long[]> runs = new List<long[]>();
            int i = 0;
            while (i < flags.Count)
            {
                if (!flags[i]) { i++; continue; }
                int j = i;
                while (j + 1 < flags.Count && flags[j + 1]) j++;
                if (j > i) runs.Add(new long[] { from + i * step, from + j * step });
                i = j + 1;
            }
            List<long[]> spans = new List<long[]>();
            foreach (long[] r in runs)
            {
                long a = Math.Max(from, r[0] - step), b = r[1] + step;
                if (spans.Count > 0 && a <= spans[spans.Count - 1][1] + 1000) { spans[spans.Count - 1][1] = b; continue; }
                spans.Add(new long[] { a, b });
            }
            return spans;
        }
    }
}
