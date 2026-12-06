using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;

namespace SubtitleStudio
{
    /// <summary>**פנים בווידאו** (0.8.35; הגלאי הוחלף ב-0.8.52): **YuNet** (`FaceNet` - רשת של 230KB בתוך ה-EXE, רצה בקוד שלנו), כמו
    /// ״טשטש את כל הפנים״ ב-MooviMaker של ״יוסי מחשבים״. עד 0.8.51 - הגלאי שמובנה בווינדוס (``Windows.Media.FaceAnalysis``); נמדד מול
    /// MooviMaker 1.3.2 על ``שיעור לדוגמה.mp4`` (5.12): הוא מצא כחצי מהפנים (426 מול 777 ״פנים-רגעים״; בקהל ברקע - 3 מול 13).
    /// הדרך: ffmpeg מוציא פריימים בצבע (`Fps` לשנייה, הצלע הארוכה `ScanSide`), הגלאי על כל אחד (`Scan`), ואז קישור לאורך
    /// זמן - אותן פנים בפריים הבא (חפיפה או מרכז קרוב) - ולכל פנים אזור שזז (`ToZones`: ריפוד לשיער ולסנטר, מסלול מצומצם, עד 10 שניות
    /// לאזור; פנים שנראו פחות מ-`MinLooks` מבטים - נזרקות).</summary>
    internal static class Faces
    {
        /// <summary>מבטים בשנייה - כמו MooviMaker (``every = 0.1``); עד 0.8.51 ארבעה.</summary>
        internal const int Fps = 10;
        /// <summary>פנים שנראו פחות מזה - כנראה טעות (כמו MooviMaker), חוץ מחיפוש בקטע של פחות מחצי שנייה, ובסצנה קצרה (עד 8 מבטים - פחות).</summary>
        internal const int MinLooks = 3;
        /// <summary>עד כמה חוטים של גלאי במקביל, וכמה פריימים במנה.</summary>
        internal static int MaxWorkers = 6, Batch = 24;
        /// <summary>**הצלע הארוכה של התמונה שבה מחפשים - 1280** (6.12; עד כאן 640, כמו MooviMaker). נמדד על ``שיעור לדוגמה.mp4`` מול
        /// הגלאי על כל פריים ב-1280 (``LeakProbe.cs`` ב-``_research\subtext-handoff\textdet``): פנים שנשארו גלויות בצריבה - 640: ‏442
        /// (11 שניות), 960: ‏185 (26), **1280: ‏77 (58)**; שילוב - 640 בכל מבט ו-1280 בכל מבט שני: ‏121 (34), בכל רביעי: ‏267 (24).
        /// MooviMaker באותו וידאו - 92 שניות. בצנזורה פנים גלויות הן הכישלון, וזמן הוא רק המתנה.</summary>
        internal static int ScanSide = 1280;

        internal class Hit
        {
            public long Ms;
            public RectangleF Box;
            public Hit(long ms, RectangleF box) { Ms = ms; Box = box; }
            /// <summary>לא פנים - **חיתוך סצנה** ברגע הזה (תיבה ריקה): ``ToZones`` לא מקשר דרכו, ואזור לא נמשך מעבר לו.</summary>
            public bool IsCut { get { return Box.Width <= 0; } }
        }

        /// <summary>חיתוך = הפרש ממוצע של יותר מזה (0-255) בין רשת של 16x9 ממוצעי בהירות בשני מבטים רצופים. נמדד על ``שיעור לדוגמה.mp4``
        /// מול ``scdet`` של ffmpeg (5.12): ‏43 החיתוכים - 27.7 ומעלה; תנועה מהירה בלי חיתוך - עד 39 (חמישה רגעים מעל 25). חיתוך מדומה רק
        /// מפצל אזור לשניים שנוגעים זה בזה; חיתוך שלא נתפס - האזור נמשך לסצנה הבאה, כמו עד 0.8.51.</summary>
        internal const double CutDiff = 20;

        /// <summary>הרשת בתוך ה-EXE נקראה (תמיד, חוץ מקובץ פגום).</summary>
        public static bool Available
        {
            get { return FaceNet.Ready(); }
        }

        /// <summary>כל הפנים בקטע, עם הזמן (יחסי לתמונה). <paramref name="progress"/> 0..1; <paramref name="cancel"/> - עצירה (מה שנמצא עד אז חוזר).</summary>
        internal static List<Hit> Scan(string path, MediaInfo mi, long fromMs, long toMs, Action<double> progress, Func<bool> cancel)
        {
            List<Hit> hits = new List<Hit>();
            if (mi == null || !mi.HasVideo || mi.Width <= 0 || mi.Height <= 0) return hits;
            if (toMs < 0 || toMs > mi.DurationMs) toMs = mi.DurationMs;
            if (fromMs < 0) fromMs = 0;
            long span = Math.Max(1, toMs - fromMs);
            // הצלע הארוכה `ScanSide` - גם בווידאו קטן יותר (פנים קטנות נמצאות טוב יותר בהגדלה)
            int side = ScanSide, w, h;
            if (mi.Width >= mi.Height) { w = side; h = (int)Math.Round(side * (double)mi.Height / mi.Width) & ~1; }
            else { h = side; w = (int)Math.Round(side * (double)mi.Width / mi.Height) & ~1; }
            if (w < 32 || h < 32) return hits;
            // **כמה פריימים במקביל** (1.11): הגלאי הוא רוב הזמן (כ-40 אלפיות לפריים 640x360 על ליבה אחת). גלאי לכל חוט (``ThreadLocal`` -
            // הוא מחזיק חוצצים), מנות של ``Batch`` פריימים, והתוצאות בסדר שלהן
            int workers = Math.Max(1, Math.Min(MaxWorkers, Environment.ProcessorCount - 1));
            System.Threading.ThreadLocal<FaceNet> dets = new System.Threading.ThreadLocal<FaceNet>(delegate { return new FaceNet(); });
            CultureInfo ic = CultureInfo.InvariantCulture;
            string args = "-hide_banner -nostdin -v quiet " + (fromMs > 0 ? "-ss " + (fromMs / 1000.0).ToString("0.###", ic) + " " : "") +
                "-i \"" + path + "\" -t " + (span / 1000.0).ToString("0.###", ic) +
                " -an -sn -vf \"fps=" + Fps + ",scale=" + w + ":" + h + ",format=bgr24\" -f rawvideo -pix_fmt bgr24 pipe:1";
            ProcessStartInfo psi = new ProcessStartInfo(Ff.Exe, args);
            psi.UseShellExecute = false; psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            using (Process p = new Process())
            {
                p.StartInfo = psi;
                p.Start();
                ChildJob.Add(p);
                p.BeginErrorReadLine();
                try
                {
                    Stream s = p.StandardOutput.BaseStream;
                    int batch = workers > 1 ? Batch : 1;
                    byte[][] frames = new byte[batch][];
                    for (int k = 0; k < batch; k++) frames[k] = new byte[w * h * 3];
                    List<FaceNet.Box>[] found = new List<FaceNet.Box>[batch];
                    double[] sig = null;
                    bool end = false;
                    for (int n = 0; !end; )
                    {
                        if (cancel != null && cancel()) break;
                        int have = 0;
                        while (have < batch)
                        {
                            byte[] frame = frames[have];
                            int got = 0;
                            while (got < frame.Length)
                            {
                                int r = s.Read(frame, got, frame.Length - got);
                                if (r <= 0) break;
                                got += r;
                            }
                            if (got < frame.Length) { end = true; break; }
                            have++;
                        }
                        if (have == 0) break;
                        if (have == 1 || workers == 1)
                            for (int k = 0; k < have; k++) found[k] = dets.Value.Detect(frames[k], w, h);
                        else
                            System.Threading.Tasks.Parallel.For(0, have, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers },
                                delegate (int k) { found[k] = dets.Value.Detect(frames[k], w, h); });
                        for (int k = 0; k < have; k++, n++)
                        {
                            long ms = fromMs + n * 1000L / Fps;
                            double[] now = Signature(frames[k], w, h);
                            if (sig != null && Diff(sig, now) > CutDiff) hits.Add(new Hit(ms, RectangleF.Empty));
                            sig = now;
                            foreach (FaceNet.Box b in found[k])
                            {
                                // פנים בקצה - התיבה של הרשת יכולה לבלוט מהתמונה
                                RectangleF r = RectangleF.FromLTRB(Math.Max(0, b.X), Math.Max(0, b.Y), Math.Min(1, b.X + b.W), Math.Min(1, b.Y + b.H));
                                if (r.Width > 0 && r.Height > 0) hits.Add(new Hit(ms, r));
                            }
                        }
                        if (progress != null) progress(Math.Min(1, (n * 1000L / Fps) / (double)span));
                    }
                }
                finally
                {
                    try { if (!p.HasExited) p.Kill(); } catch { }
                    dets.Dispose();
                }
            }
            return hits;
        }

        /// <summary>16x9 ממוצעי בהירות של פריים BGR24 (בכל גודל).</summary>
        internal static double[] Signature(byte[] bgr, int w, int h)
        {
            double[] sum = new double[144];
            int[] cnt = new int[144];
            for (int y = 0; y < h; y++)
            {
                int row = y * 9 / h * 16, i = y * w * 3;
                for (int x = 0; x < w; x++, i += 3)
                {
                    int c = row + x * 16 / w;
                    sum[c] += (bgr[i] * 29 + bgr[i + 1] * 150 + bgr[i + 2] * 77) >> 8;
                    cnt[c]++;
                }
            }
            for (int c = 0; c < 144; c++) sum[c] /= Math.Max(1, cnt[c]);
            return sum;
        }

        internal static double Diff(double[] a, double[] b)
        {
            double d = 0;
            for (int c = 0; c < a.Length; c++) d += Math.Abs(a[c] - b[c]);
            return d / a.Length;
        }

        private class Track
        {
            public List<Hit> Hits = new List<Hit>();
            public Hit Last { get { return Hits[Hits.Count - 1]; } }
        }

        private static float IoU(RectangleF a, RectangleF b)
        {
            RectangleF i = RectangleF.Intersect(a, b);
            if (i.Width <= 0 || i.Height <= 0) return 0;
            float inter = i.Width * i.Height;
            return inter / (a.Width * a.Height + b.Width * b.Height - inter);
        }

        /// <summary>כמה ״אותן פנים״ - חפיפה, ואם אין (תזוזה מהירה) - מרכז קרוב ביחס לגודל. 0 = לא אותן.</summary>
        private static float Same(RectangleF prev, RectangleF now)
        {
            // גודל שונה מאוד = פנים אחרות או צילום אחר (מעבר סצנה). בלי זה מסלול ״קפץ״ בין שני אנשים, והאזור התנפח לחצי מסך (clip.mp4)
            float ratio = Math.Max(prev.Width, now.Width) / Math.Max(0.0001f, Math.Min(prev.Width, now.Width));
            if (ratio > 1.6f) return 0;
            float iou = IoU(prev, now);
            if (iou >= 0.15f) return 1 + iou;
            float dx = (prev.X + prev.Width / 2) - (now.X + now.Width / 2), dy = (prev.Y + prev.Height / 2) - (now.Y + now.Height / 2);
            float d = (float)Math.Sqrt(dx * dx + dy * dy), size = Math.Max(prev.Width, prev.Height);
            return d < 0.7f * size ? 1 - d / (0.7f * size) : 0;
        }

        /// <summary>המסגרת של הפנים, מורחבת לשיער ולסנטר: ‏20% לכל צד, 30% למעלה, 25% למטה.</summary>
        internal static RectangleF Pad(RectangleF b)
        {
            float l = b.Left - b.Width * 0.2f, r = b.Right + b.Width * 0.2f, t = b.Top - b.Height * 0.3f, btm = b.Bottom + b.Height * 0.25f;
            l = Math.Max(0, l); t = Math.Max(0, t); r = Math.Min(1, r); btm = Math.Min(1, btm);
            return RectangleF.FromLTRB(l, t, r, btm);
        }

        /// <summary>מהפנים שנמצאו - אזורים: קישור לאורך זמן (פער של עד 0.8 שנייה = אותן פנים), ולכל פנים אזור שזז (מלבן, טשטוש חזק),
        /// מרבע שנייה לפני הראשונה עד רבע שנייה אחרי האחרונה. מסלול ארוך - כמה אזורים של עד 10 שניות (הגודל של אזור = הגדול במסלול שלו).
        /// **חיתוך סצנה** (`Hit.IsCut`, 0.8.52): לא מקשרים דרכו, ואזור לא נמשך מעבר לו - עד כאן אזור של הסצנה הקודמת טשטש עוד שליש שנייה
        /// מהבאה (ואזור של הבאה - רבע שנייה מהקודמת). בצד החדש - מבט אחד לפני החיתוך (שם הוא קרה, בין שני מבטים).</summary>
        internal static List<BlurZone> ToZones(List<Hit> hits, long durMs)
        {
            List<long> cuts = new List<long>();
            List<Hit> faces = new List<Hit>();
            foreach (Hit h in hits) { if (h.IsCut) cuts.Add(h.Ms); else faces.Add(h); }
            cuts.Sort();
            hits = faces;
            hits.Sort(delegate (Hit a, Hit b) { return a.Ms.CompareTo(b.Ms); });
            List<Track> tracks = new List<Track>();
            int i = 0;
            while (i < hits.Count)
            {
                long ms = hits[i].Ms;
                List<Hit> now = new List<Hit>();
                while (i < hits.Count && hits[i].Ms == ms) now.Add(hits[i++]);
                List<Track> open = new List<Track>();
                foreach (Track t in tracks) if (ms - t.Last.Ms <= 800 && t.Last.Ms < ms && CutAfter(cuts, t.Last.Ms) > ms) open.Add(t);
                // התאמה חמדנית: הזוג הכי דומה קודם
                while (now.Count > 0)
                {
                    float best = 0; int bh = -1; Track bt = null;
                    for (int h = 0; h < now.Count; h++)
                        foreach (Track t in open)
                        {
                            float sc = Same(t.Last.Box, now[h].Box);
                            if (sc > best) { best = sc; bh = h; bt = t; }
                        }
                    if (bt == null) break;
                    bt.Hits.Add(now[bh]); now.RemoveAt(bh); open.Remove(bt);
                }
                foreach (Hit h in now) { Track t = new Track(); t.Hits.Add(h); tracks.Add(t); }
            }

            List<BlurZone> zones = new List<BlurZone>();
            long step = 1000 / Fps;
            // חיפוש בקטע קצר מאוד (פחות מחצי שנייה) - גם מבט אחד נחשב
            bool brief = hits.Count == 0 || hits[hits.Count - 1].Ms - hits[0].Ms < 500;
            foreach (Track t in tracks)
            {
                long cutBefore = CutAtOrBefore(cuts, t.Hits[0].Ms), cutAfter = CutAfter(cuts, t.Last.Ms);
                // **סצנה קצרה** (בין שני חיתוכים): עד 6 מבטים - מבט אחד מספיק, 7-8 - שניים. בגד שעבר מול המצלמה נראה כשלושה ״חיתוכים״
                // בחצי שנייה, ופנים שנראו בין שניים מהם נזרקו (``שיעור לדוגמה.mp4``, 61.0-61.2); בכלל ״חצי מהמבטים״ עוד נזרקו פנים שנראו פעם
                // אחת לפני שהבגד כיסה אותן - ונצרבו גלויות שני פריימים. טשטוש מיותר לשליש שנייה עדיף על פנים גלויות.
                int need = (int)Math.Min(MinLooks, Math.Max(1, (SceneLooks(cutBefore, cutAfter, hits, step) - 3L) / 2));
                if (!brief && t.Hits.Count < need) continue;
                List<ZoneKey> keys = new List<ZoneKey>();
                foreach (Hit h in t.Hits) keys.Add(new ZoneKey(h.Ms, Pad(h.Box)));
                keys = Simplify(keys, 0.012f);
                long from = Math.Max(0, t.Hits[0].Ms - 250), to = t.Last.Ms + step + 250;
                if (cutBefore >= 0) from = Math.Max(from, cutBefore - step);
                to = Math.Min(to, cutAfter);
                if (durMs > 0) to = Math.Min(durMs, to);
                // עד 10 שניות לאזור (וחפיפה של נקודה אחת), כדי שהגודל הקבוע לא יתנפח כשהפנים מתקרבות למצלמה
                int start = 0;
                while (start < keys.Count)
                {
                    // לפחות שתי נקודות כשיש (אחרת אין תזוזה - וגם הלולאה לא מתקדמת)
                    int end = start + 1 < keys.Count ? start + 1 : start;
                    float minW = Math.Min(keys[start].Area.Width, keys[end].Area.Width), maxW = Math.Max(keys[start].Area.Width, keys[end].Area.Width);
                    while (end + 1 < keys.Count && keys[end + 1].Ms - keys[start].Ms <= 10000)
                    {
                        // הגודל באזור אחד קבוע (הגדול) - כשהפנים גדלות או קטנות ביותר מ-40%, אזור חדש
                        float w2 = keys[end + 1].Area.Width;
                        if (Math.Max(maxW, w2) / Math.Max(0.0001f, Math.Min(minW, w2)) > 1.4f) break;
                        minW = Math.Min(minW, w2); maxW = Math.Max(maxW, w2);
                        end++;
                    }
                    BlurZone z = new BlurZone();
                    z.Kind = "face"; z.Look = BlurZone.Blur;
                    z.Pct = 100;          // הכי חזק (מ-0.8.52 העוצמה יחסית לגודל הפנים - `BlurZone.FaceClass`)
                    z.Ellipse = false;    // טשטוש של פנים הוא תמיד עיגול רך (`BlurZone.FaceOval`); ״עיגול״ משנה רק פיקסלים ושחור
                    z.FromMs = start == 0 ? from : keys[start].Ms;
                    z.ToMs = end == keys.Count - 1 ? to : keys[end].Ms;
                    if (end > start) { z.Path = keys.GetRange(start, end - start + 1); z.Area = z.Path[0].Area; }
                    else z.Area = keys[start].Area;
                    zones.Add(z);
                    if (end == keys.Count - 1) break;
                    start = end;
                }
            }
            zones.Sort(delegate (BlurZone a, BlurZone b) { return a.FromMs.CompareTo(b.FromMs); });
            return zones;
        }

        /// <summary>כמה מבטים יש בסצנה שבין <paramref name="cutBefore"/> ל-<paramref name="cutAfter"/>. בלי חיתוך בצד - עד הפנים הראשונות/האחרונות
        /// שנמצאו (הקטע שנסרק לא ידוע כאן); ``int.MaxValue`` כשאין חיתוך בכלל.</summary>
        private static int SceneLooks(long cutBefore, long cutAfter, List<Hit> faces, long step)
        {
            if (cutBefore < 0 && cutAfter == long.MaxValue) return int.MaxValue;
            long a = cutBefore >= 0 ? cutBefore : faces[0].Ms;
            long b = cutAfter != long.MaxValue ? cutAfter : faces[faces.Count - 1].Ms + step;
            return (int)Math.Max(1, (b - a + step / 2) / step);
        }

        /// <summary>החיתוך הראשון אחרי <paramref name="ms"/> (ממוינים), או ``long.MaxValue``.</summary>
        private static long CutAfter(List<long> cuts, long ms)
        {
            foreach (long c in cuts) if (c > ms) return c;
            return long.MaxValue;
        }

        /// <summary>החיתוך האחרון עד <paramref name="ms"/> (כולל), או -1.</summary>
        private static long CutAtOrBefore(List<long> cuts, long ms)
        {
            long r = -1;
            foreach (long c in cuts) { if (c > ms) break; r = c; }
            return r;
        }

        /// <summary>מוציא את אזורי הפנים (``Kind == "face"``) שכולם בתוך <paramref name="fromMs"/>-<paramref name="toMs"/> (עם הריפוד של רבע
        /// שנייה) - לפני שמוסיפים את התוצאה של חיפוש חוזר באותו קטע. אזור שבולט מהקטע נשאר. מחזיר כמה יצאו.</summary>
        internal static int DropInside(List<BlurZone> zones, long fromMs, long toMs)
        {
            return zones.RemoveAll(delegate (BlurZone z)
            {
                if (z.Kind != "face") return false;
                long a = z.FromMs < 0 ? 0 : z.FromMs, b = z.ToMs < 0 ? long.MaxValue : z.ToMs;
                return a >= fromMs - 300 && b <= toMs + 300;
            });
        }

        /// <summary>פחות נקודות במסלול: נקודה נשארת רק כשבלעדיה הקו הישר בין שכנותיה סוטה ממנה (מרכז או גודל) ביותר מ-<paramref name="tol"/>.</summary>
        internal static List<ZoneKey> Simplify(List<ZoneKey> keys, float tol)
        {
            if (keys.Count <= 2) return keys;
            bool[] keep = new bool[keys.Count];
            keep[0] = keep[keys.Count - 1] = true;
            Mark(keys, 0, keys.Count - 1, tol, keep);
            List<ZoneKey> r = new List<ZoneKey>();
            for (int i = 0; i < keys.Count; i++) if (keep[i]) r.Add(keys[i]);
            return r;
        }

        private static void Mark(List<ZoneKey> k, int a, int b, float tol, bool[] keep)
        {
            if (b - a < 2) return;
            float worst = 0; int at = -1;
            for (int i = a + 1; i < b; i++)
            {
                double f = (k[i].Ms - k[a].Ms) / (double)Math.Max(1, k[b].Ms - k[a].Ms);
                float d = Math.Max(Math.Max(Dev(k[a].Area.X + k[a].Area.Width / 2, k[b].Area.X + k[b].Area.Width / 2, k[i].Area.X + k[i].Area.Width / 2, f),
                                            Dev(k[a].Area.Y + k[a].Area.Height / 2, k[b].Area.Y + k[b].Area.Height / 2, k[i].Area.Y + k[i].Area.Height / 2, f)),
                                   Math.Max(Dev(k[a].Area.Width, k[b].Area.Width, k[i].Area.Width, f), Dev(k[a].Area.Height, k[b].Area.Height, k[i].Area.Height, f)));
                if (d > worst) { worst = d; at = i; }
            }
            if (worst <= tol || at < 0) return;
            keep[at] = true;
            Mark(k, a, at, tol, keep);
            Mark(k, at, b, tol, keep);
        }

        private static float Dev(float va, float vb, float vi, double f) { return (float)Math.Abs(va + (vb - va) * f - vi); }
    }
}
