using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace SubtitleStudio
{
    /// <summary>עיצוב הכתוביות - משמש גם לתצוגה המקדימה וגם ליצירת ASS לצריבה.</summary>
    internal class SubStyle
    {
        public string FontName = "Arial";
        public double FontPct = 5.0;          // אחוז מגובה הווידאו
        public bool Bold = true;
        public bool Italic = false;
        public Color Primary = Color.White;
        public Color Outline = Color.Black;
        public Color Shadow = Color.FromArgb(160, 0, 0, 0);
        public Color BoxColor = Color.FromArgb(160, 0, 0, 0);
        // ביחידות ASS לסרט של 1080 שורות. עד 0.8.2: ‏2.2 ו-0.9 - בסרט של 720 זה מתאר של
        // פיקסל וחצי וצל שלא רואים, ולבן על רקע בהיר (חול, שמיים) כמעט נעלם
        public double OutlineWidth = 3.0;
        public double ShadowDepth = 2.0;
        public bool OpaqueBox = false;
        public int Alignment = 2;             // 1-9 כמו מקלדת ספרות
        public double MarginVPct = 5.0;
        public double MarginHPct = 4.0;
        public double LineSpacing = 1.0;

        // ---------- טשטוש אזור (0.8.31) ----------
        // בקשה מהמשתמשים: ״אם יש טקסט מתחת אז לפעמים לא רואים את הכתוביות״ - פס כותרת של ערוץ, כתוביות מקור צרובות. מסמנים אזור
        // בחלון העיצוב (גרירה על התמונה), בוחרים עוצמה, ומתי: כל הזמן או רק כשיש כתובית. **שייך לסרט** - נשמר בפרויקט, לא בהגדרות,
        // ונכבה כשנפתח סרט אחר (`MainForm.OpenMediaCore`).
        public bool BlurOn = false;
        /// <summary>האזור, יחסית לתמונה (0-1). ברירת המחדל - הרצועה שבה הכתוביות יושבות.</summary>
        public RectangleF BlurArea = new RectangleF(0.05f, 0.72f, 0.9f, 0.22f);
        /// <summary>עוצמה באחוזים: 100 = ״סיגמה״ של 3% מגובה התמונה (ב-1080 - ‏32 פיקסלים: טקסט לא נקרא בכלל).</summary>
        public int BlurPct = 60;
        public bool BlurOnlyWithCue = false;
        /// <summary>**״רק כשיש טקסט בווידאו״** (0.8.52, `VideoText`): הטשטוש נדלק רק כשבאזור יש טקסט צרוב. לא יחד עם `BlurOnlyWithCue`.</summary>
        public bool BlurOnlyWithText = false;
        /// <summary>הזמנים שבהם נמצא טקסט (בזמני המקור), לאזור <see cref="BlurTextArea"/> בקובץ <see cref="BlurTextMedia"/>; ‏null - עוד לא חיפשו.
        /// הרשימה לא משתנה אחרי שנוצרה (מחליפים אותה) - `Clone` חולק אותה.</summary>
        public List<long[]> BlurTextSpans;
        public RectangleF BlurTextArea;
        public string BlurTextMedia;

        /// <summary>יש חיפוש של טקסט שמתאים לאזור ולקובץ.</summary>
        internal bool BlurTextReady(string media)
        {
            return BlurTextSpans != null && BlurTextArea == BlurArea && string.Equals(BlurTextMedia, media, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>האם בזמן <paramref name="ms"/> יש טקסט באזור (לפי החיפוש).</summary>
        internal bool BlurTextAt(long ms)
        {
            List<long[]> s = BlurTextSpans;
            if (s == null) return false;
            foreach (long[] r in s) if (ms >= r[0] && ms <= r[1]) return true;
            return false;
        }

        /// <summary>**אזורי טשטוש וצנזורה לפי זמן** (0.8.34, WORKPLAN 2כט; בנימין: ״לטשטש קטע לפי בחירת אזור וזמן... למטרות צנזורה״).
        /// נוספים על הטשטוש שלמעלה (שמגן על הכתוביות). כמו הוא - שייכים לסרט.</summary>
        public System.Collections.Generic.List<BlurZone> Zones = new System.Collections.Generic.List<BlurZone>();

        public SubStyle Clone()
        {
            SubStyle s = (SubStyle)MemberwiseClone();
            // עותק אמיתי של הרשימה - אחרת עריכה בחלון שבוטלה הייתה משנה את המקור
            s.Zones = new System.Collections.Generic.List<BlurZone>();
            foreach (BlurZone z in Zones) s.Zones.Add(z.Clone());
            return s;
        }

        /// <summary>עוצמת הטשטוש בפיקסלים של תמונה בגובה <paramref name="h"/>.</summary>
        internal double BlurSigma(double h) { return Math.Max(0.5, BlurPct / 100.0 * h * 0.03); }

        /// <summary>האזור בפיקסלים של סרט ברוחב w וגובה h - זוגי (צבע 4:2:0) ובתוך התמונה; ריק כשקטן מ-8.</summary>
        internal Rectangle BlurPixels(int w, int h)
        {
            RectangleF a = BlurArea;
            int x = Math.Max(0, (int)Math.Round(a.X * w)) & ~1, y = Math.Max(0, (int)Math.Round(a.Y * h)) & ~1;
            int r = Math.Min(w, (int)Math.Round((a.X + a.Width) * w)), b = Math.Min(h, (int)Math.Round((a.Y + a.Height) * h));
            int ww = (r - x) & ~1, hh = (b - y) & ~1;
            return ww < 8 || hh < 8 ? Rectangle.Empty : new Rectangle(x, y, ww, hh);
        }

        /// <summary>**הטשטוש לצריבה:** תחילת שרשרת המסננים, לפני ``subtitles=`` (``split`` ← ``crop`` ← ``gblur`` ← ``overlay`` במקום); ריק
        /// כשאין. ״רק כשיש כתובית״ - ``enable`` עם ``between`` לכל רצף של כתוביות (<paramref name="cues"/> כבר בזמני הקובץ שיוצא). השרשרת
        /// נכתבת לקובץ (``-/vf``) - בסרט של אלפי כתוביות היא ארוכה משורת פקודה של ווינדוס. נבדק במנוע: האזור מטושטש רק בזמנים האלה.</summary>
        internal string BlurGraph(int w, int h, System.Collections.Generic.List<Cue> cues)
        {
            return BlurGraph(w, h, cues, 0);
        }

        /// <summary>כמו למעלה, ועוד אזורי הצנזורה (`Zones`), כל אחד בזמנים שלו - מוזזים ב-<paramref name="shiftMs"/> כשנצרב רק קטע.</summary>
        internal string BlurGraph(int w, int h, System.Collections.Generic.List<Cue> cues, long shiftMs)
        {
            return BlurGraph(w, h, cues, shiftMs, null, null);
        }

        /// <summary>**כמה עוד, אחרי סוף של אזור, הוא מוסתר בצריבה** (אלפיות; 0.8.48) - כמעט פריים אחד. בעצירה הנגן מראה את הפריים הראשון **מהמקום
        /// שלו והלאה**, ו״סוף כאן״ נרשם במקום עצמו: הפריים שהמשתמש ראה מוסתר הוא עד פריים אחד אחריו, ובצריבה יצא גלוי (נמדד: עצירה ב-2.51 בסרט
        /// של 25 פריימים מראה את 2.52). קצת פחות מפריים שלם - כדי שסוף שנופל בדיוק על פריים לא יסתיר גם את הבא. נקבע לפני צריבה לפי קצב
        /// הפריימים (`TailFor`); ‏0 - בדיוק לפי הזמן.</summary>
        internal double ZoneTailMs;

        internal static double TailFor(double fps) { return fps > 1 && fps <= 120 ? 1000.0 / fps - 0.1 : 39.9; }

        /// <param name="dir">תיקיית הצריבה, ו-<paramref name="prefix"/> לשמות - הרבה אזורים נצרבים שם עם קובצי פקודות (`BlurZone.SlotBoxes`).</param>
        internal string BlurGraph(int w, int h, System.Collections.Generic.List<Cue> cues, long shiftMs, string dir, string prefix)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(SubtitleBlurGraph(w, h, cues, shiftMs));
            // **הרבה אזורים - מסכה, לא שרשרת** (0.8.35). שרשרת של split←crop←overlay לכל אזור מאטה את ffmpeg מעריכית: נמדד על clip.mp4
            // (10 שניות): ‏12 אזורים 1.3 שניות, ‏16 - 12.6, ‏24 - לא נגמר (גם באזורים פשוטים). חיפוש פנים מוסיף עשרות. מעל `ChainMax` - לכל
            // מראה ועוצמה: המראה על כל התמונה פעם אחת, מסכה אפורה שבה כל אזור מלבן לבן בזמן שלו (drawbox עם enable - נח מחוץ לזמן),
            // ושכבה אחת דרך המסכה. עיגולים נשארים בשרשרת (המסכה מלבנים בלבד).
            // **אזורי פנים (0.8.52) - תמיד במסכה**, קבוצה לכל מראה, עוצמה וצורה; הטשטוש והפיקסלים יחסיים לפנים שעל המסך (`BlurZone.FaceLevels`).
            // שאר האזורים - כמו עד כאן (עד `ChainMax` מהם - בשרשרת)
            int plain = 0;
            foreach (BlurZone z in Zones) if (!z.IsFace) plain++;
            Dictionary<string, List<BlurZone>> groups = new Dictionary<string, List<BlurZone>>();
            List<string> order = new List<string>();
            for (int i = 0; i < Zones.Count; i++)
            {
                BlurZone z = Zones[i];
                string key;
                if (z.IsFace)
                    key = "face:" + z.Look + ":" + z.Pct + ":" + z.FaceOval;
                else if (plain <= ChainMax || z.Ellipse) { sb.Append(z.GraphTail(w, h, shiftMs, "z" + i, ZoneTailMs)); continue; }
                else key = z.Look == BlurZone.Black ? "black" : z.Look + ":" + z.Pct;
                if (!groups.ContainsKey(key)) { groups[key] = new List<BlurZone>(); order.Add(key); }
                groups[key].Add(z);
            }
            for (int g = 0; g < order.Count; g++) sb.Append(BlurZone.MaskGraph(groups[order[g]], w, h, shiftMs, "m" + g, dir, prefix, ZoneTailMs));
            return sb.ToString();
        }

        /// <summary>מעל כמה אזורים עוברים למסכה (`BlurZone.MaskGraph`).</summary>
        internal static int ChainMax = 8;

        private string SubtitleBlurGraph(int w, int h, System.Collections.Generic.List<Cue> cues, long shiftMs)
        {
            if (!BlurOn) return "";
            Rectangle px = BlurPixels(w, h);
            if (px.IsEmpty) return "";
            string enable = "";
            // ״רק כשיש טקסט בווידאו״ (0.8.52): הזמנים מהחיפוש (`VideoText.Find`, לפני הצריבה), מוזזים לתחילת הקטע שנצרב. בלי חיפוש
            // (לא אמור לקרות - הצריבה מחפשת קודם) - כל הזמן: עדיף טשטוש מיותר על טקסט שמסתיר את הכתוביות
            if (BlurOnlyWithText && BlurTextSpans != null && BlurTextArea == BlurArea)
            {
                List<string> e = new List<string>();
                foreach (long[] r in BlurTextSpans)
                {
                    long a = r[0] - shiftMs, b = r[1] - shiftMs;
                    if (b <= 0) continue;
                    e.Add(Between(Math.Max(0, a), b));
                }
                if (e.Count == 0) return "";
                enable = ":enable='" + BlurZone.AnyOf(e) + "'";
            }
            else if (BlurOnlyWithCue)
            {
                List<string> e = new List<string>();
                long a = -1, b = -1;
                System.Collections.Generic.List<Cue> sorted = new System.Collections.Generic.List<Cue>(cues ?? new System.Collections.Generic.List<Cue>());
                sorted.Sort(delegate (Cue p, Cue q) { return p.Start.CompareTo(q.Start); });
                foreach (Cue c in sorted)
                {
                    if (c.End <= c.Start || c.End <= 0) continue;
                    long s = Math.Max(0, c.Start);
                    if (a >= 0 && s <= b + 200) { b = Math.Max(b, c.End); continue; }     // רצף - טשטוש אחד, בלי הבהוב ביניהן
                    if (a >= 0) e.Add(Between(a, b));
                    a = s; b = c.End;
                }
                if (a >= 0) e.Add(Between(a, b));
                if (e.Count == 0) return "";
                enable = ":enable='" + BlurZone.AnyOf(e) + "'";
            }
            string s2 = BlurSigma(h).ToString("0.##", CultureInfo.InvariantCulture);
            return string.Format(CultureInfo.InvariantCulture,
                "split[sx_a][sx_b];[sx_b]crop={0}:{1}:{2}:{3},format=gbrp,gblur=sigma={4}:steps=2[sx_bl];[sx_a][sx_bl]overlay={2}:{3}{5},",
                px.Width, px.Height, px.X, px.Y, s2, enable);
        }

        private static string Between(long a, long b)
        {
            return string.Format(CultureInfo.InvariantCulture, "between(t,{0:0.###},{1:0.###})", a / 1000.0, b / 1000.0);
        }

        /// <summary>**הטשטוש בתצוגה**, על הפריים שכבר צויר ב-<paramref name="video"/>: האזור מהפריים מטושטש באמת - שלושה מעברים של ממוצע
        /// נע לכל כיוון (״boxes for gauss״, קרוב מאוד לגאוסיאני), באותה עוצמה יחסית כמו ``gblur`` בצריבה, וקצוות משוכפלים כמו שם.
        /// **לא הקטנה והגדלה:** נמדד (``hp-tools\blur-compare.ps1``) - בעוצמה גבוהה היא נתנה ״מדרגות״, והפער מהצריבה היה שליש מהטשטוש עצמו.</summary>
        public void RenderBlur(Graphics g, RectangleF video, Bitmap frame)
        {
            if (!BlurOn || frame == null || video.Width < 4 || video.Height < 4) return;
            Rectangle src = BlurPixels(frame.Width, frame.Height);
            if (src.IsEmpty) return;
            float kx = video.Width / frame.Width, ky = video.Height / frame.Height;
            RectangleF dest = new RectangleF(video.X + src.X * kx, video.Y + src.Y * ky, src.Width * kx, src.Height * ky);
            InterpolationMode oldI = g.InterpolationMode;
            PixelOffsetMode oldP = g.PixelOffsetMode;
            try
            {
                using (Bitmap part = frame.Clone(src, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    GaussBlur(part, BlurSigma(frame.Height));
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(part, dest);
                }
            }
            catch { }
            finally { g.InterpolationMode = oldI; g.PixelOffsetMode = oldP; }
        }

        /// <summary>**אזורי הצנזורה בתצוגה** (0.8.34), לפי הזמן - כמו בצריבה (`BlurZone.Graph`): טשטוש (`GaussBlur`, אותה סיגמה יחסית), פיקסלים
        /// (הקטנה ממוצעת והגדלה בלי החלקה, אותה משבצת יחסית), או שחור; עיגול - חיתוך באליפסה.</summary>
        public void RenderZones(Graphics g, RectangleF video, Bitmap frame, long posMs) { RenderZonesWith(g, video, frame, posMs, -1); }

        /// <param name="always">אזור (לפי מספרו) שמצויר גם מחוץ לזמן שלו - זה שעורכים עכשיו בחלון ״טשטוש וצנזורה״. ‏-1 - אין.</param>
        public void RenderZonesWith(Graphics g, RectangleF video, Bitmap frame, long posMs, int always)
        {
            if (frame == null || video.Width < 4 || video.Height < 4) return;
            // **העוצמה של הפנים - לפי הפנים שעל המסך עכשיו**, כמו בצריבה (`BlurZone.FaceLevels`): לכל מראה, עוצמה וצורה - הגדולה והקטנה
            double aspect = frame.Width / (double)frame.Height;
            Dictionary<string, int[]> levels = new Dictionary<string, int[]>();
            for (int zi = 0; zi < Zones.Count; zi++)
            {
                BlurZone z = Zones[zi];
                if (!z.IsFace || (zi != always && !z.ActiveAt(posMs))) continue;
                string key = z.Look + ":" + z.Pct + ":" + z.FaceOval;
                int c = z.FaceClass(aspect);
                int[] lv;
                if (!levels.TryGetValue(key, out lv)) levels[key] = new int[] { c, c };
                else { lv[0] = Math.Max(lv[0], c); lv[1] = Math.Min(lv[1], c); }
            }
            for (int zi = 0; zi < Zones.Count; zi++)
            {
                BlurZone z = Zones[zi];
                if (zi != always && !z.ActiveAt(posMs)) continue;
                if (z.IsFace) { int[] lv = levels[z.Look + ":" + z.Pct + ":" + z.FaceOval]; RenderFace(g, video, frame, z, posMs, lv[0], lv[1]); continue; }
                Rectangle src = z.PixelsAt(posMs, frame.Width, frame.Height);
                if (src.IsEmpty) continue;
                float kx = video.Width / frame.Width, ky = video.Height / frame.Height;
                RectangleF dest = new RectangleF(video.X + src.X * kx, video.Y + src.Y * ky, src.Width * kx, src.Height * ky);
                GraphicsState saved = g.Save();
                try
                {
                    if (z.Ellipse)
                        using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(dest); g.SetClip(p, CombineMode.Intersect); }
                    if (z.Look == BlurZone.Black) { g.FillRectangle(Brushes.Black, dest); continue; }
                    using (Bitmap part = frame.Clone(src, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        if (z.Look == BlurZone.Pixels)
                        {
                            int k = z.Block(frame.Height);
                            using (Bitmap small = new Bitmap(Math.Max(1, src.Width / k), Math.Max(1, src.Height / k)))
                            {
                                using (Graphics sg = Graphics.FromImage(small))
                                {
                                    sg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                                    sg.DrawImage(part, 0, 0, small.Width, small.Height);
                                }
                                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                                g.PixelOffsetMode = PixelOffsetMode.Half;
                                g.DrawImage(small, dest);
                            }
                        }
                        else
                        {
                            GaussBlur(part, Math.Max(0.5, z.Pct / 100.0 * frame.Height * 0.03));
                            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(part, dest);
                        }
                    }
                }
                catch { }
                finally { g.Restore(saved); }
            }
        }

        /// <summary>**אזור פנים בתצוגה** (0.8.52) - כמו בצריבה (`BlurZone.MaskGraph` עם `IsFace`): המלבן המדויק של הרגע (`RectAt`), עוצמה לפי
        /// הפנים הגדולות שעל המסך (<paramref name="maxCls"/>; `FaceClass`), טשטוש בעיגול רך (שלושת המלבנים של `OvalRects`, ומסכה מטושטשת
        /// לפי הקטנות - <paramref name="minCls"/>), ופיקסלים ברשת שמתחילה בפינת התמונה (כמו ``pixelize`` בצריבה).</summary>
        internal static void RenderFace(Graphics g, RectangleF video, Bitmap frame, BlurZone z, long posMs, int maxCls, int minCls)
        {
            int fw = frame.Width, fh = frame.Height;
            RectangleF r = z.RectAt(posMs);
            Rectangle box = Rectangle.FromLTRB(Math.Max(0, (int)Math.Round(r.Left * fw)), Math.Max(0, (int)Math.Round(r.Top * fh)),
                                               Math.Min(fw, (int)Math.Round(r.Right * fw)), Math.Min(fh, (int)Math.Round(r.Bottom * fh)));
            if (box.Width < 2 || box.Height < 2) return;
            float kx = video.Width / fw, ky = video.Height / fh;
            bool oval = z.FaceOval;
            double feather = oval && z.Look != BlurZone.Black ? BlurZone.FaceFeatherPx(minCls, fh) : 0;
            int m = (int)Math.Ceiling(feather * 3);
            Rectangle src = Rectangle.Intersect(new Rectangle(box.X - m, box.Y - m, box.Width + 2 * m, box.Height + 2 * m), new Rectangle(0, 0, fw, fh));
            RectangleF dest = new RectangleF(video.X + src.X * kx, video.Y + src.Y * ky, src.Width * kx, src.Height * ky);
            GraphicsState saved = g.Save();
            try
            {
                using (Bitmap part = frame.Clone(src, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    if (z.Look == BlurZone.Pixels) Pixelate(part, src.X, src.Y, BlurZone.FacePixels(maxCls, z.Pct, fh));
                    else if (z.Look == BlurZone.Blur) GaussBlur(part, BlurZone.FaceBlurPx(maxCls, z.Pct, fh));
                    else using (Graphics pg = Graphics.FromImage(part)) pg.Clear(Color.Black);
                    if (oval)
                        using (Bitmap mask = new Bitmap(src.Width, src.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                        {
                            using (Graphics mg = Graphics.FromImage(mask))
                            {
                                mg.Clear(Color.Black);
                                foreach (RectangleF q in BlurZone.OvalRects(new RectangleF(box.X - src.X, box.Y - src.Y, box.Width, box.Height)))
                                    mg.FillRectangle(Brushes.White, Rectangle.Round(q));
                            }
                            if (feather > 0) GaussBlur(mask, feather);
                            SetAlpha(part, mask);
                        }
                    g.InterpolationMode = z.Look == BlurZone.Pixels ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(part, dest);
                }
            }
            catch { }
            finally { g.Restore(saved); }
        }

        /// <summary>פיקסלים במקום: משבצות של <paramref name="block"/> ברשת שמתחילה בפינת התמונה (<paramref name="ox"/>, <paramref name="oy"/> -
        /// איפה החלק בתמונה), כל משבצת - הממוצע של מה שבתוכה.</summary>
        internal static void Pixelate(Bitmap bmp, int ox, int oy, double block)
        {
            int w = bmp.Width, h = bmp.Height;
            System.Drawing.Imaging.BitmapData d = bmp.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadWrite,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                int stride = d.Stride;
                byte[] buf = new byte[stride * h];
                System.Runtime.InteropServices.Marshal.Copy(d.Scan0, buf, 0, buf.Length);
                for (int by = (int)Math.Floor(oy / block); by * block < oy + h; by++)
                {
                    int y0 = Math.Max(0, (int)Math.Round(by * block) - oy), y1 = Math.Min(h, (int)Math.Round((by + 1) * block) - oy);
                    if (y1 <= y0) continue;
                    for (int bx = (int)Math.Floor(ox / block); bx * block < ox + w; bx++)
                    {
                        int x0 = Math.Max(0, (int)Math.Round(bx * block) - ox), x1 = Math.Min(w, (int)Math.Round((bx + 1) * block) - ox);
                        if (x1 <= x0) continue;
                        long sb = 0, sg = 0, sr = 0, n = 0;
                        for (int y = y0; y < y1; y++)
                            for (int x = x0, i = y * stride + x0 * 4; x < x1; x++, i += 4) { sb += buf[i]; sg += buf[i + 1]; sr += buf[i + 2]; n++; }
                        byte b = (byte)(sb / n), gg = (byte)(sg / n), rr = (byte)(sr / n);
                        for (int y = y0; y < y1; y++)
                            for (int x = x0, i = y * stride + x0 * 4; x < x1; x++, i += 4) { buf[i] = b; buf[i + 1] = gg; buf[i + 2] = rr; }
                    }
                }
                System.Runtime.InteropServices.Marshal.Copy(buf, 0, d.Scan0, buf.Length);
            }
            finally { bmp.UnlockBits(d); }
        }

        /// <summary>השקיפות של <paramref name="bmp"/> = הבהירות של <paramref name="mask"/> (באותו גודל).</summary>
        private static void SetAlpha(Bitmap bmp, Bitmap mask)
        {
            Rectangle all = new Rectangle(0, 0, bmp.Width, bmp.Height);
            System.Drawing.Imaging.BitmapData d = bmp.LockBits(all, System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            System.Drawing.Imaging.BitmapData md = mask.LockBits(all, System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                byte[] a = new byte[d.Stride * bmp.Height], b = new byte[md.Stride * bmp.Height];
                System.Runtime.InteropServices.Marshal.Copy(d.Scan0, a, 0, a.Length);
                System.Runtime.InteropServices.Marshal.Copy(md.Scan0, b, 0, b.Length);
                for (int y = 0; y < bmp.Height; y++)
                    for (int x = 0; x < bmp.Width; x++) a[y * d.Stride + x * 4 + 3] = b[y * md.Stride + x * 4 + 2];
                System.Runtime.InteropServices.Marshal.Copy(a, 0, d.Scan0, a.Length);
            }
            finally { bmp.UnlockBits(d); mask.UnlockBits(md); }
        }

        /// <summary>טשטוש גאוסיאני משוער במקום: שלושה ממוצעים נעים בכל כיוון, ברוחבים שמתאימים לסיגמה (Kovesi).</summary>
        internal static void GaussBlur(Bitmap bmp, double sigma)
        {
            if (sigma < 0.3) return;
            int w = bmp.Width, h = bmp.Height;
            System.Drawing.Imaging.BitmapData d = bmp.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadWrite,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                int stride = d.Stride;
                byte[] buf = new byte[stride * h];
                System.Runtime.InteropServices.Marshal.Copy(d.Scan0, buf, 0, buf.Length);
                int[] boxes = BoxesFor(sigma, 3);
                byte[] tmp = new byte[buf.Length];
                foreach (int bw in boxes)
                {
                    int r = (bw - 1) / 2;
                    BoxPass(buf, tmp, w, h, stride, r, true);
                    BoxPass(tmp, buf, w, h, stride, r, false);
                }
                System.Runtime.InteropServices.Marshal.Copy(buf, 0, d.Scan0, buf.Length);
            }
            finally { bmp.UnlockBits(d); }
        }

        private static int[] BoxesFor(double sigma, int n)
        {
            double wIdeal = Math.Sqrt(12 * sigma * sigma / n + 1);
            int wl = (int)Math.Floor(wIdeal); if (wl % 2 == 0) wl--;
            int wu = wl + 2;
            double mIdeal = (12 * sigma * sigma - n * wl * wl - 4 * n * wl - 3 * n) / (-4 * wl - 4);
            int m = (int)Math.Round(mIdeal);
            int[] r = new int[n];
            for (int i = 0; i < n; i++) r[i] = Math.Max(1, i < m ? wl : wu);
            return r;
        }

        /// <summary>ממוצע נע ברדיוס r, שורה-שורה (horizontal) או עמודה-עמודה; מחוץ לתמונה - הפיקסל שבקצה.</summary>
        private static void BoxPass(byte[] s, byte[] t, int w, int h, int stride, int r, bool horizontal)
        {
            int n = horizontal ? w : h, lines = horizontal ? h : w;
            int step = horizontal ? 4 : stride;
            double inv = 1.0 / (2 * r + 1);
            for (int line = 0; line < lines; line++)
            {
                int baseI = horizontal ? line * stride : line * 4;
                for (int c = 0; c < 4; c++)
                {
                    int first = s[baseI + c], last = s[baseI + (n - 1) * step + c];
                    int acc = r * first;                                     // החלון של הפיקסל הראשון: r העתקים של הקצה, ואז 0..r
                    for (int k = 0; k < r; k++) acc += s[baseI + Math.Min(k, n - 1) * step + c];
                    for (int i = 0; i < n; i++)
                    {
                        int add = i + r < n ? s[baseI + (i + r) * step + c] : last;
                        acc += add;
                        t[baseI + i * step + c] = (byte)Math.Min(255, acc * inv + 0.5);
                        int rem = i - r >= 0 ? s[baseI + (i - r) * step + c] : first;
                        acc -= rem;
                    }
                }
            }
        }
        /// <summary>הריפוד של הרקע סביב הטקסט, בפיקסלים של הסרט: חמישית מגודל הגופן.</summary>
        internal static double BoxPad(double fontPx) { return Math.Round(fontPx * 0.2, 1); }

        private static string AssColor(Color c, bool invertAlpha)
        {
            int a = invertAlpha ? 255 - c.A : c.A;
            return "&H" + a.ToString("X2") + c.B.ToString("X2") + c.G.ToString("X2") + c.R.ToString("X2");
        }

        /// <summary>שורת הסגנון **לצריבה** - במנוע שלנו.</summary>
        public string ToAssStyleLine(int videoH) { return StyleLine(videoH, true); }

        /// <summary>שורת הסגנון **לקובץ ASS שנשמר ולערוץ נפרד** - נגן אחר יציג אותם. ‏**רקע כאן = BorderStyle 3** (מלבן לכל שורה
        /// בצבע ובשקיפות של BoxColor, בלי מתאר לאותיות): את 4 מכירים רק libass חדש; VSFilter ו-libass ישן מציירים במקומו **צל מוזז**
        /// בגודל הריפוד ובצבע הרקע. ריפוד דק - שורות שקופות-למחצה חופפות בפס של פעמיים הריפוד, וזה נראה כהה יותר.</summary>
        public string ToAssStyleLineForPlayers(int videoH) { return StyleLine(videoH, false); }

        private string StyleLine(int videoH, bool burn)
        {
            double fs = videoH * FontPct / 100.0;
            double mv = videoH * MarginVPct / 100.0;
            double mh = videoH * MarginHPct / 100.0;
            double scale = videoH / 1080.0;
            if (scale < 0.4) scale = 0.4;
            string[] f = new string[]
            {
                "Main",
                FontName,
                Math.Round(fs).ToString(CultureInfo.InvariantCulture),
                AssColor(Primary, true),
                AssColor(Color.FromArgb(255, 255, 0, 0), true),
                AssColor(OpaqueBox && !burn ? BoxColor : Outline, true),
                // ‏**רקע = BorderStyle 4** (0.8.28): מלבן אחד מאחורי כל הכתובית, בצבע ובשקיפות של BoxColor, והטקסט שומר על המתאר
                // שלו; הריפוד סביב הטקסט הוא ערך ״הצל״ (נמדד ב-libass של המנוע: צל 10 = 10 פיקסלים מכל צד). עד כאן BorderStyle 3 -
                // קופסה לכל שורה **בצבע המתאר, אטומה**: הסרט קיבל שחור מלא, וחלון העיצוב הראה רקע שקוף-למחצה
                AssColor(OpaqueBox ? (burn ? BoxColor : Color.Transparent) : Shadow, true),
                Bold ? "-1" : "0",
                Italic ? "-1" : "0",
                "0", "0",
                "100", "100", "0", "0",
                OpaqueBox ? (burn ? "4" : "3") : "1",
                (OpaqueBox && !burn ? Math.Round(fs * 0.08, 1) : OutlineWidth * scale).ToString("0.#", CultureInfo.InvariantCulture),
                (OpaqueBox ? (burn ? BoxPad(fs) : 0) : ShadowDepth * scale).ToString("0.#", CultureInfo.InvariantCulture),
                Alignment.ToString(CultureInfo.InvariantCulture),
                Math.Round(mh).ToString(CultureInfo.InvariantCulture),
                Math.Round(mh).ToString(CultureInfo.InvariantCulture),
                Math.Round(mv).ToString(CultureInfo.InvariantCulture),
                // ‏**‎-1, לא 177.** ב-libass רק ‎-1 מזהה את כיוון השורה לפי התו הראשון; כל ערך
                // אחר כופה בסיס משמאל לימין. עברית נקייה לא נפגעה מזה, אבל שורה עם מילה
                // באנגלית נצרבה בסדר הפוך: ״לורד אלטמן מבית Open AI.״ יצא עם ״Open AI.״
                // בקצה הימני (נמצא על סרטון אמיתי, 0.8.2). העוגנים של Formats.RtlFix נשארים:
                // הם קובעים את התו הראשון, ומכאן את הכיוון
                "-1"
            };
            return "Style: " + string.Join(",", f);
        }

        // ---------- ציור תצוגה מקדימה ----------
        /// <summary>מצייר כתובית על מלבן הווידאו (מדמה את התוצאה הסופית).</summary>
        public void Render(Graphics g, RectangleF video, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            SmoothingMode oldS = g.SmoothingMode;
            System.Drawing.Text.TextRenderingHint oldT = g.TextRenderingHint;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

            float fontPx = (float)(video.Height * FontPct / 100.0);
            if (fontPx < 6) fontPx = 6;
            FontStyle fs = FontStyle.Regular;
            if (Bold) fs |= FontStyle.Bold;
            if (Italic) fs |= FontStyle.Italic;
            // מטמן: הציור קורה 30 פעמים בשנייה כל עוד כתובית על המסך,
            // ואין שום סיבה לבנות גופן חדש בכל פריים.
            // ‏**הגודל ב-ASS הוא גובה התא (עולה + יורד), לא גובה ה-em** כמו ב-GDI+. עד 0.8.2
            // התצוגה ציירה את Arial גדול ב-12% מהצריבה, והמשתמש בחר גודל לפי תמונה לא נכונה
            Font font = CachedFont(FontName, fontPx * EmPerCell(FontName, fs), fs);

            // אותו תיקון bidi שנעשה בדרך לצריבה, אחרת התצוגה המקדימה
            // מראה דבר אחד והקובץ שייצא יראה אחר - וזה הגרוע משניהם.
            float marginV = (float)(video.Height * MarginVPct / 100.0);
            float marginH = (float)(video.Height * MarginHPct / 100.0);
            string[] lines = Wrap(g, font, Formats.RtlFix(text).Replace("\r\n", "\n").Split('\n'), video.Width - 2 * marginH);
            // ‏**שורה = גובה התא (גודל הגופן), כמו ב-libass** - לא GetHeight, שמוסיף את ״רווח השורות״ של הגופן: בכתובית של חמש שורות
            // בסרטון לאורך התצוגה יצאה גבוהה ב-8 פיקסלים מהצריבה (0.8.28, ``hp-tools\style-compare.ps1``)
            float lineH = fontPx * (float)LineSpacing;
            float totalH = lineH * lines.Length;

            int vAlign = (Alignment - 1) / 3;      // 0=תחתון 1=אמצע 2=עליון
            int hAlign = (Alignment - 1) % 3;      // 0=שמאל 1=מרכז 2=ימין

            float top;
            if (vAlign == 0) top = video.Bottom - marginV - totalH;
            else if (vAlign == 1) top = video.Y + (video.Height - totalH) / 2f;
            else top = video.Y + marginV;

            // באותו יחס כמו ToAssStyleLine (‏1080 = הערך כמו שהוא). עד 0.8.2 כאן היה עוד ‎×2.2,
            // והתצוגה הראתה מתאר עבה פי שניים ממה שנצרב
            float outline = (float)(OutlineWidth * video.Height / 1080.0);
            float shadow = (float)(ShadowDepth * video.Height / 1080.0);

            StringFormat sfRtl = new StringFormat(StringFormat.GenericTypographic);
            sfRtl.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.DirectionRightToLeft;
            sfRtl.Alignment = StringAlignment.Center;
            sfRtl.LineAlignment = StringAlignment.Near;
            // **שורה בלי עברית - משמאל לימין, כמו ב-libass** (0.8.22; ‏Encoding -1 = לפי האות הראשונה, ו-RtlFix לא נוגע
            // בשורה לועזית). עד כאן התצוגה הראתה ״.Subtitles in English, too״, והצריבה את הנכון.
            StringFormat sfLtr = new StringFormat(StringFormat.GenericTypographic);
            sfLtr.FormatFlags |= StringFormatFlags.NoWrap;
            sfLtr.Alignment = StringAlignment.Center;
            sfLtr.LineAlignment = StringAlignment.Near;

            RectangleF[] boxes = new RectangleF[lines.Length];
            float minX = float.MaxValue, maxX = float.MinValue;
            for (int i = 0; i < lines.Length; i++)
            {
                string ln = lines[i];
                if (ln.Length == 0) continue;
                SizeF sz = g.MeasureString(ln, font, 100000, Theme.HasRtl(ln) ? sfRtl : sfLtr);
                float x;
                if (hAlign == 1) x = video.X + (video.Width - sz.Width) / 2f;
                else if (hAlign == 0) x = video.X + marginH;
                else x = video.Right - marginH - sz.Width;
                boxes[i] = new RectangleF(x, top + i * lineH, sz.Width, lineH);
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x + sz.Width);
            }

            // ‏**רקע: מלבן אחד מאחורי כל הכתובית**, כמו BorderStyle 4 של libass (`ToAssStyleLine`): הטקסט עם המתאר, ועוד `BoxPad`
            // מכל צד. עד 0.8.28 - מלבן לכל שורה, ברוחב אחר מהצריבה (``hp-tools\style-compare.ps1``)
            if (OpaqueBox && maxX > minX)
            {
                float pad = outline + (float)BoxPad(fontPx);
                using (SolidBrush bb = new SolidBrush(BoxColor))
                    g.FillRectangle(bb, minX - pad, top - pad, maxX - minX + 2 * pad, (lines.Length - 1) * lineH + fontPx + 2 * pad);
            }

            for (int i = 0; i < lines.Length; i++)
            {
                string ln = lines[i];
                if (ln.Length == 0) continue;
                StringFormat sf = Theme.HasRtl(ln) ? sfRtl : sfLtr;
                RectangleF box = boxes[i];

                // ‏**כמו libass: צורת האותיות, מתאר שהוא קו סביבה, וצל שהוא כל הצורה הזאת מוזזת.**
                // עד 0.8.2 המתאר היה העתקים מוזזים במעגל, והצל היה רק האותיות - מתחת למתאר
                // הוא לא נראה בכלל, בזמן שבצריבה הוא כן. עם רקע אין צל: ״הצל״ הוא הריפוד של הרקע
                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddString(ln, font.FontFamily, (int)font.Style, font.Size,
                        new RectangleF(box.X, box.Y, box.Width, lineH + 4), sf);
                    if (!OpaqueBox && shadow > 0.2f)
                    {
                        using (Matrix m = new Matrix()) { m.Translate(shadow, shadow); path.Transform(m); }
                        using (SolidBrush sb2 = new SolidBrush(Shadow)) g.FillPath(sb2, path);
                        if (outline > 0.3f)
                            using (Pen sp = new Pen(Shadow, outline * 2)) { sp.LineJoin = LineJoin.Round; g.DrawPath(sp, path); }
                        using (Matrix m = new Matrix()) { m.Translate(-shadow, -shadow); path.Transform(m); }
                    }
                    if (outline > 0.3f)
                        using (Pen op = new Pen(Outline, outline * 2)) { op.LineJoin = LineJoin.Round; g.DrawPath(op, path); }
                    using (SolidBrush pb = new SolidBrush(Primary)) g.FillPath(pb, path);
                }
            }

            sfRtl.Dispose();
            sfLtr.Dispose();
            g.SmoothingMode = oldS;
            g.TextRenderingHint = oldT;
        }

        /// <summary>**שורה רחבה מהמסך נשברת כמו ב-libass** (``WrapStyle: 0`` ב-`Formats.ToAss`; 0.8.28). עד כאן התצוגה ציירה אותה בשורה אחת
        /// שנחתכה בשני הקצוות, והצריבה שברה לשתיים - מי שהגדיל את הגופן ראה דבר אחר ממה שיצא (``hp-tools\style-compare.ps1``). כמו שם:
        /// קודם שבירה חמדנית ברווח האחרון שנכנס ברוחב (פחות השוליים), ואז מילים עוברות מסוף שורה לתחילת הבאה כל עוד ההפרש באורך קטן -
        /// כך העליונה יוצאת הרחבה. מילה אחת רחבה מהמסך - נשארת כמו שהיא.</summary>
        private static string[] Wrap(Graphics g, Font font, string[] lines, float maxW)
        {
            System.Collections.Generic.List<string> r = new System.Collections.Generic.List<string>();
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
                Func<string, float> w = delegate (string s) { return s.Length == 0 ? 0 : g.MeasureString(s.Trim(), font, 100000, sf).Width; };
                foreach (string line in lines)
                {
                    string[] words = line.Split(' ');
                    if (maxW <= 0 || words.Length < 2 || w(line) <= maxW) { r.Add(line); continue; }
                    System.Collections.Generic.List<int> starts = new System.Collections.Generic.List<int>();
                    starts.Add(0);
                    for (int i = 1; i < words.Length; i++)
                        if (w(string.Join(" ", words, starts[starts.Count - 1], i - starts[starts.Count - 1] + 1)) > maxW) starts.Add(i);
                    for (int k = 1; k < starts.Count; k++)
                    {
                        int end = k + 1 < starts.Count ? starts[k + 1] : words.Length;
                        while (starts[k] - 1 > starts[k - 1])
                        {
                            float l1 = w(string.Join(" ", words, starts[k - 1], starts[k] - starts[k - 1]));
                            float l2 = w(string.Join(" ", words, starts[k], end - starts[k]));
                            float n1 = w(string.Join(" ", words, starts[k - 1], starts[k] - 1 - starts[k - 1]));
                            float n2 = w(string.Join(" ", words, starts[k] - 1, end - starts[k] + 1));
                            if (Math.Abs(n1 - n2) < Math.Abs(l1 - l2)) starts[k]--; else break;
                        }
                    }
                    for (int k = 0; k < starts.Count; k++)
                    {
                        int end = k + 1 < starts.Count ? starts[k + 1] : words.Length;
                        r.Add(string.Join(" ", words, starts[k], end - starts[k]));
                    }
                }
            }
            return r.ToArray();
        }

        private static readonly System.Collections.Generic.Dictionary<string, Font> _fontCache =
            new System.Collections.Generic.Dictionary<string, Font>();
        private static readonly System.Collections.Generic.Dictionary<string, float> _emPerCell =
            new System.Collections.Generic.Dictionary<string, float>();

        /// <summary>כמה em יש בגובה התא של הגופן. ‏Arial: ‏0.895.</summary>
        private static float EmPerCell(string name, FontStyle style)
        {
            string key = name + "|" + (int)style;
            float r;
            lock (_emPerCell) { if (_emPerCell.TryGetValue(key, out r)) return r; }
            r = 1f;
            try
            {
                FontFamily ff = CachedFont(name, 20, style).FontFamily;
                FontStyle s = ff.IsStyleAvailable(style) ? style : FontStyle.Regular;
                int cell = ff.GetCellAscent(s) + ff.GetCellDescent(s);
                if (cell > 0) r = ff.GetEmHeight(s) / (float)cell;
                if (r < 0.5f || r > 1.2f) r = 1f;
            }
            catch { r = 1f; }
            lock (_emPerCell) _emPerCell[key] = r;
            return r;
        }

        /// <summary>גופן מהמטמון. הוא חי כל חיי התהליך בכוונה - יש בו
        /// לכל היותר כמה עשרות ערכים, וזה זול מלבנות אחד לכל פריים.</summary>
        private static Font CachedFont(string name, float px, FontStyle style)
        {
            // עיגול לרבע פיקסל: גודל הווידאו משתנה בגרירה, ובלי זה
            // המטמון היה מתמלא בגרסה לכל פיקסל של שינוי גודל
            float q = (float)(Math.Round(px * 4.0) / 4.0);
            if (q < 6) q = 6;
            string key = name + "|" + q.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                         "|" + (int)style;
            Font f;
            lock (_fontCache)
            {
                if (_fontCache.TryGetValue(key, out f)) return f;
                try { f = new Font(name, q, style, GraphicsUnit.Pixel); }
                catch { f = new Font("Arial", q, style, GraphicsUnit.Pixel); }
                if (_fontCache.Count > 64)
                {
                    // חובה לשחרר לפני הניקוי: כל Font מחזיק ידית GDI, וגרירת
                    // החלון מחליפה את המטמון שוב ושוב.
                    foreach (Font old in _fontCache.Values) { try { old.Dispose(); } catch { } }
                    _fontCache.Clear();
                }
                _fontCache[key] = f;
            }
            return f;
        }

        public string Describe()
        {
            return FontName + " · " + FontPct.ToString("0.#") + "%" + (Bold ? Lang.T(" · מודגש") : "") + (OpaqueBox ? Lang.T(" · רקע") : "");
        }
    }

    /// <summary>**אזור טשטוש / צנזורה** (0.8.34, WORKPLAN 2כט): מלבן יחסי בתמונה, מ-עד (או כל הסרט), ומראה - טשטוש, פיקסלים, או כיסוי
    /// שחור; מלבן או עיגול. הרעיונות מ-MooviMaker (``Models\BlurArea.cs``); הציור שלנו - ב-ffmpeg, בשרשרת של הצריבה.</summary>
    internal class BlurZone
    {
        public const int Blur = 0, Pixels = 1, Black = 2;

        public RectangleF Area = new RectangleF(0.35f, 0.3f, 0.3f, 0.3f);
        /// <summary>מתי, בזמני הסרט. ‏-1 = מההתחלה / עד הסוף.</summary>
        public long FromMs = -1, ToMs = -1;
        public int Look = Blur;
        /// <summary>עוצמה לטשטוש ולפיקסלים (5-100), כמו `SubStyle.BlurPct`.</summary>
        public int Pct = 60;
        public bool Ellipse;
        /// <summary>**אזור שזז** (0.8.35): נקודות זמן ← מלבן (פנים שנמצאו, מעקב). null - עומד במקום (`Area`). בכל רגע המלבן בגודל הגדול
        /// במסלול, ומרכזו נע בקו ישר בין הנקודות - אותו חישוב בתצוגה (`AreaAt`) ובצריבה (`Graph`: ביטוי של t ב-crop וב-overlay).</summary>
        public List<ZoneKey> Path;
        /// <summary>מאיפה הוא בא: ״face״ (חיפוש פנים), ״track״ (מעקב), או null - סומן ביד.</summary>
        public string Kind;

        public bool Moving { get { return Path != null && Path.Count > 1; } }

        /// <summary>אזור של ״למצוא פנים״ (`Faces.ToZones`). **מ-0.8.52 נצרב תמיד במסכה** (`MaskGraph`), במלבן המדויק של כל רגע (`RectAt`),
        /// בעוצמה לפי גודל הפנים (`FaceClass`) ובטשטוש - בעיגול רך (`OvalRects`, `FaceFeather`); והתצוגה כמוהו (`SubStyle.RenderFace`).</summary>
        internal bool IsFace { get { return Kind == "face"; } }

        /// <summary>**המלבן המדויק ברגע הזה** (0.8.52): גם המרכז וגם הגודל בקו ישר בין הנקודות, כמו MooviMaker (``BlurSpot.Lerp``).
        /// `AreaAt` נותן את הגודל הגדול במסלול (בשרשרת ``crop`` הוא בגודל קבוע) - בפנים שמתקרבות למצלמה מלבן מנופח.</summary>
        public RectangleF RectAt(long ms)
        {
            if (!Moving) return Area;
            int n = Path.Count;
            if (ms <= Path[0].Ms) return Path[0].Area;
            if (ms >= Path[n - 1].Ms) return Path[n - 1].Area;
            int i = 0;
            while (i < n - 2 && Path[i + 1].Ms <= ms) i++;
            RectangleF a = Path[i].Area, b = Path[i + 1].Area;
            float f = (float)((ms - Path[i].Ms) / (double)Math.Max(1, Path[i + 1].Ms - Path[i].Ms));
            return new RectangleF(a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f, a.Width + (b.Width - a.Width) * f, a.Height + (b.Height - a.Height) * f);
        }

        /// <summary>**גודל הפנים, במדרגות של פי 2** (0.8.52): הצלע הקצרה של המלבן הגדול במסלול, בפיקסלים של תמונה בגובה 1080 (כך התצוגה
        /// המוקטנת והצריבה מקבלות אותה מדרגה). לפיו העוצמה של אזור פנים - **יחסית לפנים, לא לתמונה**: עד 0.8.51 הטשטוש היה לפי גובה התמונה,
        /// ופנים בתקריב (חצי מסך) עוד היו מזוהות גם ב-100. אזורים באותה מדרגה נצרבים במסכה אחת.</summary>
        internal int FaceClass(double aspect)
        {
            SizeF s = Moving ? MaxSize() : Area.Size;
            double px = Math.Max(4, Math.Min(s.Width * aspect, s.Height) * 1080);
            return (int)Math.Round(Math.Log(px, 2));
        }

        /// <summary>הטשטוש של אזור פנים (סיגמה, בפיקסלים של תמונה בגובה 1080): ב-100 - כרבע מהמלבן (MooviMaker ״חזק״: חמישית).</summary>
        internal static double FaceSigma(int cls, int pct) { return Math.Max(1, Math.Pow(2, cls) * (0.06 + 0.16 * pct / 100.0)); }
        /// <summary>משבצת הפיקסלים של אזור פנים (בגובה 1080): ב-100 - שש משבצות לרוחב המלבן, ב-60 - עשר (MooviMaker: שמונה).</summary>
        internal static double FaceBlock(int cls, int pct) { return Math.Max(2, Math.Pow(2, cls) / (16 - 10 * pct / 100.0)); }
        /// <summary>הקצה הרך של עיגול (סיגמה של המסכה, בגובה 1080): 5% מהמלבן - נאכל מהריפוד שסביב הפנים, לא מהפנים.</summary>
        internal static double FaceFeather(int cls) { return Math.Max(1, Math.Pow(2, cls) * 0.05); }
        /// <summary>אזור פנים בעיגול: טשטוש תמיד, ומראה אחר כשבחרו ״עיגול״.</summary>
        internal bool FaceOval { get { return Look == Blur || Ellipse; } }

        /// <summary>**העיגול** של אזור פנים: חמישה מלבנים מהגבוה והצר עד הרחב והנמוך - מלבן בפינות מעוגלות, ו-drawbox יודע לצייר אותם (המסכה
        /// היא מלבנים). הליבה של הפנים (בלי הריפוד של `Faces.Pad`) כולה בתוך האמצעי. חמישה ולא שלושה: הריכוך של המסכה לפי הפנים הקטנות
        /// שעל המסך (`FaceLevels`), ובשלושה - לפנים גדולות לידן היו פינות מדורגות.</summary>
        internal static RectangleF[] OvalRects(RectangleF b)
        {
            float[,] k = { { 0.5f, 1f }, { 0.74f, 0.94f }, { 0.86f, 0.86f }, { 0.94f, 0.74f }, { 1f, 0.5f } };
            RectangleF[] r = new RectangleF[5];
            for (int i = 0; i < 5; i++)
                r[i] = new RectangleF(b.X + b.Width * (1 - k[i, 0]) / 2, b.Y + b.Height * (1 - k[i, 1]) / 2, b.Width * k[i, 0], b.Height * k[i, 1]);
            return r;
        }

        public BlurZone Clone()
        {
            BlurZone z = (BlurZone)MemberwiseClone();
            if (Path != null) z.Path = new List<ZoneKey>(Path);
            return z;
        }

        /// <summary>**הסוף בפנים** (0.8.48), כמו בצריבה (``between`` כולל את שני הקצוות). עד אז ״סוף כאן״ כיבה בתצוגה את האזור באותו רגע:
        /// התמונה שעליה לחצו הוצגה גלויה, עם ״האזור שנבחר לא מוסתר בזמן הזה״.</summary>
        public bool ActiveAt(long ms) { return (FromMs < 0 || ms >= FromMs) && (ToMs < 0 || ms <= ToMs); }

        /// <summary>הגודל של המלבן הזז - הגדול במסלול (יחסי).</summary>
        internal SizeF MaxSize()
        {
            float w = 0, h = 0;
            foreach (ZoneKey k in Path) { w = Math.Max(w, k.Area.Width); h = Math.Max(h, k.Area.Height); }
            return new SizeF(Math.Min(1, w), Math.Min(1, h));
        }

        private static PointF Center(RectangleF r) { return new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); }

        /// <summary>איפה האזור ברגע הזה (יחסי). עומד - `Area`; זז - הגודל הגדול, סביב מרכז שנע בקו ישר בין הנקודות, בתוך התמונה.</summary>
        public RectangleF AreaAt(long ms)
        {
            if (!Moving) return Area;
            SizeF s = MaxSize();
            PointF c;
            if (ms <= Path[0].Ms) c = Center(Path[0].Area);
            else if (ms >= Path[Path.Count - 1].Ms) c = Center(Path[Path.Count - 1].Area);
            else
            {
                int i = 0;
                while (i < Path.Count - 2 && Path[i + 1].Ms <= ms) i++;
                PointF a = Center(Path[i].Area), b = Center(Path[i + 1].Area);
                double f = (ms - Path[i].Ms) / (double)Math.Max(1, Path[i + 1].Ms - Path[i].Ms);
                c = new PointF((float)(a.X + (b.X - a.X) * f), (float)(a.Y + (b.Y - a.Y) * f));
            }
            float x = Math.Max(0, Math.Min(1 - s.Width, c.X - s.Width / 2)), y = Math.Max(0, Math.Min(1 - s.Height, c.Y - s.Height / 2));
            return new RectangleF(x, y, s.Width, s.Height);
        }

        /// <summary>האזור בפיקסלים ברגע מסוים (לתצוגה).</summary>
        internal Rectangle PixelsAt(long ms, int w, int h) { return PixelsOf(AreaAt(ms), w, h); }

        /// <summary>האזור בפיקסלים - זוגי ובתוך התמונה; ריק כשקטן מ-8 (כמו `SubStyle.BlurPixels`).</summary>
        internal Rectangle Pixels_(int w, int h) { return PixelsOf(Area, w, h); }

        private static Rectangle PixelsOf(RectangleF a, int w, int h)
        {
            int x = Math.Max(0, (int)Math.Round(a.X * w)) & ~1, y = Math.Max(0, (int)Math.Round(a.Y * h)) & ~1;
            int r = Math.Min(w, (int)Math.Round((a.X + a.Width) * w)), b = Math.Min(h, (int)Math.Round((a.Y + a.Height) * h));
            int ww = (r - x) & ~1, hh = (b - y) & ~1;
            return ww < 8 || hh < 8 ? Rectangle.Empty : new Rectangle(x, y, ww, hh);
        }

        /// <summary>גודל משבצת הפיקסלים: בעוצמה 60 בסרט של 1080 - בערך 37 פיקסלים.</summary>
        internal int Block(int h) { return Math.Max(4, (int)Math.Round(h * (0.01 + 0.04 * Pct / 100.0))); }

        /// <summary>קטע בשרשרת: ``split`` ← ``crop`` ← המראה ← (עיגול: שקיפות מחוץ לאליפסה) ← ``overlay`` עם ``enable`` לפי הזמן. ריק כשהאזור
        /// קטן מדי, או כשכולו לפני הקטע שנצרב (<paramref name="shiftMs"/>).</summary>
        internal string Graph(int w, int h, long shiftMs, string tag) { return GraphTail(w, h, shiftMs, tag, 0); }

        /// <param name="tail">כמה עוד אחרי הסוף (`SubStyle.ZoneTailMs`).</param>
        internal string GraphTail(int w, int h, long shiftMs, string tag, double tail)
        {
            Rectangle px = Pixels_(w, h);
            string posX = null, posY = null;
            if (Moving)
            {
                // הגודל קבוע (הגדול במסלול) והמקום ביטוי של t - crop ו-overlay מחשבים אותו בכל פריים
                SizeF s = MaxSize();
                int bw = Math.Min(w, (int)Math.Round(s.Width * w)) & ~1, bh = Math.Min(h, (int)Math.Round(s.Height * h)) & ~1;
                if (bw < 8 || bh < 8) return "";
                px = new Rectangle(0, 0, bw, bh);
                List<double> ts = new List<double>(), xs = new List<double>(), ys = new List<double>();
                foreach (ZoneKey k in Path)
                {
                    ts.Add((k.Ms - shiftMs) / 1000.0);
                    xs.Add((k.Area.X + k.Area.Width / 2) * w - bw / 2.0);
                    ys.Add((k.Area.Y + k.Area.Height / 2) * h - bh / 2.0);
                }
                posX = PathExpr(ts, xs, 0, w - bw);
                posY = PathExpr(ts, ys, 0, h - bh);
            }
            if (px.IsEmpty) return "";
            double a = FromMs < 0 ? -1 : FromMs - shiftMs, b = ToMs < 0 ? -1 : ToMs - shiftMs + tail;
            // נגמר לפני הקטע שנצרב (או בתחילתו) - לא נכנס. בלי זה ``b`` שלילי נקרא ״עד הסוף״, והאזור טשטש את כל הקטע (23.10)
            if (ToMs >= 0 && b <= 0) return "";
            if (a >= 0 && b >= 0 && b <= a) return "";
            string enable = "";
            if (a > 0 || b >= 0)
                enable = string.Format(CultureInfo.InvariantCulture, ":enable='between(t,{0:0.###},{1:0.#####})'",
                    Math.Max(0, a) / 1000.0, b >= 0 ? b / 1000.0 : 1e7);
            // **הזמן גם למסננים הכבדים** (gblur, ‏geq, ‏drawbox): מחוץ לזמן שלהם הם מעבירים את הפריים כמו שהוא. בלי זה כל אזור עיגול
            // הריץ geq על כל פריים בסרט - 98 אזורי פנים ב-clip.mp4 לא סיימו 20 שניות של צריבה בעשר דקות
            string look;
            if (Look == Black) look = "drawbox=x=0:y=0:w=iw:h=ih:color=black:t=fill" + enable;
            else if (Look == Pixels)
            {
                int k = Block(h);
                int sw = Math.Max(1, px.Width / k), sh = Math.Max(1, px.Height / k);
                look = string.Format(CultureInfo.InvariantCulture, "scale={0}:{1}:flags=area,scale={2}:{3}:flags=neighbor", sw, sh, px.Width, px.Height);
            }
            else look = "format=gbrp,gblur=sigma=" + Math.Max(0.5, Pct / 100.0 * h * 0.03).ToString("0.##", CultureInfo.InvariantCulture) + ":steps=2" + enable;
            if (Ellipse)
                look += ",format=gbrap,geq=r='r(X,Y)':g='g(X,Y)':b='b(X,Y)':a='if(lte(pow((X-W/2)/(W/2),2)+pow((Y-H/2)/(H/2),2),1),255,0)'" + enable;
            string at = posX != null ? "x='" + posX + "':y='" + posY + "'"
                                     : px.X.ToString(CultureInfo.InvariantCulture) + ":" + px.Y.ToString(CultureInfo.InvariantCulture);
            return string.Format(CultureInfo.InvariantCulture,
                "split[{4}_a][{4}_b];[{4}_b]crop={0}:{1}:{5},{2}[{4}_l];[{4}_a][{4}_l]overlay={5}{3},",
                px.Width, px.Height, look, enable, tag, at);
        }

        /// <summary>חלקי זמן (בזמני הסרט) עם מלבן קבוע לכל אחד - למסכה. עומד: חלק אחד. זז: לפני הנקודה הראשונה ואחרי האחרונה - במקום, ובאמצע
        /// חלק לכל חצי שנייה לכל היותר, והמלבן מכסה את המקום בתחילתו ובסופו (מכסה קצת יותר בתנועה מהירה - בצנזורה עדיף).</summary>
        internal List<ZoneSeg> Segments()
        {
            List<ZoneSeg> r = new List<ZoneSeg>();
            long a = FromMs < 0 ? 0 : FromMs, b = ToMs < 0 ? 10000000000L : ToMs;
            if (b <= a) return r;
            if (!Moving) { r.Add(new ZoneSeg(Area, a, b)); return r; }
            // **פנים (0.8.52): חלק לכל מבט (עשירית שנייה), במלבן המדויק** (`RectAt`) - הכיסוי זז עם הפנים ובגודל שלהן. עד כאן חצי שנייה,
            // בגודל הגדול במסלול: מלבן מנופח שקפץ פעמיים בשנייה
            bool face = IsFace;
            long step = face ? 100 : 500;
            long k0 = Path[0].Ms, k1 = Path[Path.Count - 1].Ms;
            if (a < k0) r.Add(new ZoneSeg(face ? RectAt(k0) : AreaAt(k0), a, Math.Min(b, k0)));
            long s = Math.Max(a, k0), e = Math.Min(b, k1);
            for (long t = s; t < e; )
            {
                long t2 = Math.Min(e, t + step);
                RectangleF u;
                if (face)
                {
                    u = RectangleF.Union(RectAt(t), RectAt(t2));
                    foreach (ZoneKey k in Path) if (k.Ms > t && k.Ms < t2) u = RectangleF.Union(u, k.Area);
                }
                else u = RectangleF.Union(AreaAt(t), AreaAt(t2));
                r.Add(new ZoneSeg(u, t, t2));
                t = t2;
            }
            if (b > k1) r.Add(new ZoneSeg(face ? RectAt(k1) : AreaAt(k1), Math.Max(a, k1), b));
            return r;
        }

        /// <summary>**הרבה אזורים באותו מראה ועוצמה - מסכה** (ראו `SubStyle.BlurGraph`): שחור - מלבנים ישר על התמונה; טשטוש/פיקסלים - המראה
        /// על כל התמונה פעם אחת (הטשטוש נח מחוץ לזמנים של כולם), מסכה אפורה מאותו פריים - שחורה, ומלבן לבן לכל חלק בזמן שלו - ושכבה אחת
        /// דרכה (alphamerge ← overlay). העומק קבוע - לא תלוי במספר האזורים.</summary>
        internal static string MaskGraph(List<BlurZone> zones, int w, int h, long shiftMs, string tag)
        {
            return MaskGraph(zones, w, h, shiftMs, tag, null, null, 0);
        }

        /// <param name="dir">תיקיית העבודה של הצריבה (עם <paramref name="prefix"/>) - לקובצי הפקודות של ״מלבנים נודדים״ (`SlotBoxes`); null - בלי.</param>
        internal static string MaskGraph(List<BlurZone> zones, int w, int h, long shiftMs, string tag, string dir, string prefix, double tail)
        {
            CultureInfo ic = CultureInfo.InvariantCulture;
            System.Text.StringBuilder boxes = new System.Text.StringBuilder();
            List<double[]> spans = new List<double[]>();
            List<double[]> segs = new List<double[]>();
            BlurZone z0 = zones[0];
            bool black = z0.Look == Black;
            // **פנים (0.8.52):** העוצמה לפי הפנים שעל המסך (`FaceLevels`); עיגול = שלושה מלבנים ומסכה רכה
            bool face = z0.IsFace, oval = face && z0.FaceOval;
            foreach (BlurZone z in zones)
                foreach (ZoneSeg sg in z.Segments())
                {
                    // התוספת רק לחלק האחרון של האזור (זה שנגמר בסוף שלו)
                    double more = z.ToMs >= 0 && sg.To == z.ToMs ? tail : 0;
                    double from = Math.Max(0, (sg.From - shiftMs) / 1000.0), to = Math.Min(1e7, (sg.To - shiftMs + more) / 1000.0);
                    if (to <= from) continue;
                    if (PixelsOf(sg.Area, w, h).IsEmpty) continue;
                    string en = string.Format(ic, "between(t,{0:0.###},{1:0.#####})", from, to);
                    spans.Add(new double[] { from, to });
                    foreach (RectangleF part in oval ? OvalRects(sg.Area) : new RectangleF[] { sg.Area })
                    {
                        Rectangle px = PixelsOf(part, w, h);
                        if (px.IsEmpty) continue;
                        boxes.AppendFormat(ic, "drawbox=x={0}:y={1}:w={2}:h={3}:color={4}:t=fill:enable='{5}',", px.X, px.Y, px.Width, px.Height, black ? "black" : "white", en);
                        segs.Add(new double[] { from, to, px.X, px.Y, px.Width, px.Height });
                    }
                }
            if (boxes.Length == 0) return "";
            // **הרבה מלבנים - ״מלבנים נודדים״** (1.11): כל פריים עובר על כל ה-drawbox בשרשרת, אז הזמן גדל בריבוע של אורך הסרט. נמדד: 4 שניות
            // של סרט עם 1,000 מלבנים - 0.7 שניות, עם 20,000 - 16; חיפוש פנים בסרט של חצי שעה נותן כ-15,000, כלומר שעות של צריבה.
            // במקומם - כמה מלבנים כמו פנים שעל המסך בבת אחת, ש-``sendcmd`` מזיז בזמנים: 20,000 - 1.4 שניות
            if (dir != null && segs.Count > SlotsFrom)
            {
                boxes.Length = 0;
                boxes.Append(SlotBoxes(segs, black ? "black" : "white", tag, dir, prefix)).Append(',');
            }
            if (black) return boxes.ToString();
            // **מתי המראה רץ** - איחוד הזמנים של כל החלקים (רצופים ונוגעים - אחד). עד 0.8.52 ביטוי לכל חלק: מעל 300 בלי ``enable``, והטשטוש רץ
            // על כל פריים. עם חלק לכל עשירית שנייה בפנים, וקבוצה לכל מדרגת גודל - הצריבה של ``שיעור לדוגמה.mp4`` עלתה מ-37 ל-186 שניות
            spans.Sort(delegate (double[] p, double[] q) { return p[0].CompareTo(q[0]); });
            List<string> when = new List<string>();
            for (int i = 0; i < spans.Count; )
            {
                double a = spans[i][0], b = spans[i][1];
                int j = i + 1;
                while (j < spans.Count && spans[j][0] <= b + 0.05) { b = Math.Max(b, spans[j][1]); j++; }
                when.Add(string.Format(ic, "between(t,{0:0.###},{1:0.#####})", a, b));
                i = j;
            }
            string look;
            string whenAny = when.Count <= 300 ? ":enable='" + AnyOf(when) + "'" : "";
            string masks = boxes.ToString().TrimEnd(',');
            string levels = "";
            if (face)
            {
                // **פנים: העוצמה לפי הפנים שעל המסך** (0.8.52) - הטשטוש / הפיקסלים לפי הגדולות שבהן (אף פנים לא מקבלות פחות ממה שלהן), והקצה
                // הרך לפי הקטנות (שלא יאכל אותן). ``sendcmd`` משנה אותם כשהפנים שעל המסך משתנות. **שכבה אחת לכל אזורי הפנים:** קבוצה לכל מדרגת
                // גודל הכפילה את השכבה (מסכה, alphamerge, overlay - רצות על כל פריים, גם בלי פנים): שש מדרגות - פי חמישה בזמן הצריבה
                int maxCls, minCls;
                levels = FaceLevels(zones, w, h, shiftMs, tail, tag, dir, prefix, oval, out maxCls, out minCls);
                if (z0.Look == Pixels)
                    look = string.Format(ic, "pixelize@{0}_v=w={1}:h={1}", tag, FacePixels(maxCls, z0.Pct, h)) + whenAny;
                else
                    look = string.Format(ic, "format=gbrp,gblur@{0}_v=sigma={1:0.##}:steps=2", tag, FaceBlurPx(maxCls, z0.Pct, h)) + whenAny;
                // הקצה הרך של העיגול: המסכה עצמה מטושטשת (אפור, מישור אחד). **``format=gray`` לפני - חובה:** ``drawbox`` לא מצייר על אפור
                // (ffmpeg ממיר ל-yuvj444p), ובלי להחזיר במפורש ``gblur`` נשאר שם והמעבר ל-``alphamerge`` דוחס לטווח 16-235. נמדד: בתוך
                // הפנים 92% טשטוש ו-8% מהפנים האמיתיות (עיניים ופה נראו), ומחוץ להן 6% טשטוש על כל התמונה
                if (oval) masks += string.Format(ic, ",format=gray,gblur@{0}_f=sigma={1:0.##}:steps=2", tag, FaceFeatherPx(minCls, h)) + whenAny;
            }
            else if (z0.Look == Pixels)
            {
                int k = z0.Block(h);
                look = string.Format(ic, "scale={0}:{1}:flags=area,scale={2}:{3}:flags=neighbor", Math.Max(1, w / k), Math.Max(1, h / k), w, h);
            }
            else
                look = "format=gbrp,gblur=sigma=" + Math.Max(0.5, z0.Pct / 100.0 * h * 0.03).ToString("0.##", ic) + ":steps=2" + whenAny;
            return string.Format(ic,
                "{3}split[{0}_a][{0}_b];[{0}_b]{1}[{0}_l];[{0}_a]split[{0}_o][{0}_m];[{0}_m]format=gray,drawbox=x=0:y=0:w=iw:h=ih:color=black:t=fill,{2}[{0}_k];" +
                "[{0}_l][{0}_k]alphamerge[{0}_la];[{0}_o][{0}_la]overlay,",
                tag, look, masks, levels);
        }

        /// <summary>העוצמות של אזור פנים בתמונה בגובה <paramref name="h"/> (מעוגלות - כך גם הפקודות וגם התצוגה מקבלות אותו מספר). משבצת
        /// הפיקסלים זוגית: ``pixelize`` מחלק אותה בשניים למישורי הצבע (yuv420), ובמשבצת אי-זוגית הצבע זולג על הקצוות של המשבצות.</summary>
        internal static double FaceBlurPx(int cls, int pct, int h) { return Math.Round(Math.Max(0.5, FaceSigma(cls, pct) * h / 1080.0), 2); }
        internal static int FacePixels(int cls, int pct, int h) { return Math.Max(2, 2 * (int)Math.Round(FaceBlock(cls, pct) * h / 1080.0 / 2)); }
        internal static double FaceFeatherPx(int cls, int h) { return Math.Round(Math.Max(0.5, FaceFeather(cls) * h / 1080.0), 2); }

        /// <summary>**מדרגות הגודל של הפנים שעל המסך, לאורך הצריבה:** הגדולה והקטנה בכל רגע (מעבר על תחילות וסופים, עם מונה לכל מדרגה).
        /// כותב לתיקייה קובצי ``sendcmd`` שמשנים את העוצמה בכל שינוי, ומחזיר את קטע השרשרת שקורא אותם (ריק - בלי תיקייה, ואז העוצמה
        /// לפי הגדולה והקטנה בכל הקטע). <paramref name="maxCls"/>/<paramref name="minCls"/> - ההתחלה.</summary>
        private static string FaceLevels(List<BlurZone> zones, int w, int h, long shiftMs, double tail, string tag, string dir, string prefix, bool oval,
            out int maxCls, out int minCls)
        {
            CultureInfo ic = CultureInfo.InvariantCulture;
            double aspect = w / (double)h;
            List<KeyValuePair<double, int>> ev = new List<KeyValuePair<double, int>>();   // זמן, מדרגה (+1 נכנס / -1 יוצא מקודד בסימן)
            int lo = int.MaxValue, hi = int.MinValue;
            foreach (BlurZone z in zones)
            {
                double from = z.FromMs < 0 ? 0 : Math.Max(0, (z.FromMs - shiftMs) / 1000.0);
                double to = z.ToMs < 0 ? 1e7 : (z.ToMs - shiftMs + tail) / 1000.0;
                if (to <= from) continue;
                int c = z.FaceClass(aspect);
                lo = Math.Min(lo, c); hi = Math.Max(hi, c);
                ev.Add(new KeyValuePair<double, int>(from, c + 1000));
                ev.Add(new KeyValuePair<double, int>(to, -(c + 1000)));
            }
            if (ev.Count == 0) { maxCls = minCls = 10; return ""; }
            maxCls = hi; minCls = lo;
            if (dir == null) return "";
            // יציאות לפני כניסות באותו רגע (אזור שנגמר כשאחר מתחיל לא נספר פעמיים)
            ev.Sort(delegate (KeyValuePair<double, int> p, KeyValuePair<double, int> q)
            {
                int c = p.Key.CompareTo(q.Key);
                return c != 0 ? c : p.Value.CompareTo(q.Value);
            });
            int[] count = new int[64];
            List<string> lines = new List<string>();
            int curMax = -1, curMin = -1;
            bool first = true;
            for (int i = 0; i < ev.Count; )
            {
                double t = ev[i].Key;
                while (i < ev.Count && ev[i].Key == t)
                {
                    int v = ev[i].Value, c = Math.Abs(v) - 1000;
                    c = Math.Max(0, Math.Min(63, c));
                    count[c] += v > 0 ? 1 : -1;
                    i++;
                }
                int mx = -1, mn = -1;
                for (int c = 63; c >= 0; c--) if (count[c] > 0) { mx = c; break; }
                for (int c = 0; c < 64; c++) if (count[c] > 0) { mn = c; break; }
                if (mx < 0) continue;   // אין פנים - המראה כבוי ממילא (enable); נשארים על מה שהיה
                if (first) { maxCls = mx; minCls = mn; first = false; curMax = mx; curMin = mn; continue; }
                if (mx == curMax && (mn == curMin || !oval)) continue;
                System.Text.StringBuilder cmd = new System.Text.StringBuilder(t.ToString("0.###", ic)).Append(' ');
                if (zones[0].Look == Pixels) { int k = FacePixels(mx, zones[0].Pct, h); cmd.AppendFormat(ic, "pixelize@{0}_v w {1}, pixelize@{0}_v h {1}", tag, k); }
                // **גם ``sigmaV``:** ``gblur`` קובע את האנכי פעם אחת, בהתחלה (-1 = כמו האופקי), ופקודה של ``sigma`` משנה רק את האופקי. נמדד:
                // המסכה של פנים קטנות נמרחה לגובה בריכוך של הגדולות שהיו קודם - והן יצאו כמעט גלויות
                else cmd.AppendFormat(ic, "gblur@{0}_v sigma {1:0.##}, gblur@{0}_v sigmaV {1:0.##}", tag, FaceBlurPx(mx, zones[0].Pct, h));
                if (oval) cmd.AppendFormat(ic, ", gblur@{0}_f sigma {1:0.##}, gblur@{0}_f sigmaV {1:0.##}", tag, FaceFeatherPx(mn, h));
                lines.Add(cmd.Append(';').ToString());
                curMax = mx; curMin = mn;
            }
            if (lines.Count == 0) return "";
            System.Text.StringBuilder chain = new System.Text.StringBuilder();
            for (int f = 0; f * SlotFileLines < lines.Count; f++)
            {
                string name = prefix + "_" + tag + "_lv" + f + ".txt";
                System.Text.StringBuilder file = new System.Text.StringBuilder();
                for (int i = f * SlotFileLines; i < Math.Min(lines.Count, (f + 1) * SlotFileLines); i++) file.Append(lines[i]).Append('\n');
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, name), file.ToString(), new System.Text.UTF8Encoding(false));
                chain.Append("sendcmd=f=").Append(name).Append(',');
            }
            return chain.ToString();
        }

        /// <summary>מעל כמה מלבנים במסכה עוברים ל״מלבנים נודדים״ (`SlotBoxes`). מתחת - כמו עד 1.11 (נבדק בפיקסלים).</summary>
        internal static int SlotsFrom = 200;
        /// <summary>כמה שורות לכל קובץ פקודות: ``sendcmd`` קורא קובץ גדול בזמן שגדל בריבוע (20,000 שורות בקובץ אחד - 32 שניות; ב-20 קבצים - אפס).</summary>
        internal const int SlotFileLines = 1000;

        /// <summary>**״מלבנים נודדים״:** כל חלק זמן (``segs``: מ, עד, x, y, רוחב, גובה) מקבל ״משבצת״ - drawbox אחד שפנוי באותו זמן; מספר המשבצות
        /// הוא כמה מלבנים יש על המסך בבת אחת. ``sendcmd`` (בקבצים של `SlotFileLines` שורות, ליד הצריבה) שם כל משבצת במקום שלה בתחילת החלק,
        /// ומזיז אותה אל מחוץ לתמונה בסופו - אלא אם החלק הבא שלה מתחיל באותו רגע (אז רק המקום משתנה; בלי זה שתי פקודות באותו זמן
        /// היו יוצאות בסדר לא ידוע). מחזיר את קטע השרשרת, בלי פסיק בסוף.</summary>
        private static string SlotBoxes(List<double[]> segs, string color, string tag, string dir, string prefix)
        {
            CultureInfo ic = CultureInfo.InvariantCulture;
            segs.Sort(delegate (double[] a, double[] b) { return a[0].CompareTo(b[0]); });
            List<double> slotEnd = new List<double>();
            List<List<double[]>> bySlot = new List<List<double[]>>();
            foreach (double[] s in segs)
            {
                int k = slotEnd.FindIndex(delegate (double e) { return e <= s[0] + 1e-9; });
                if (k < 0) { k = slotEnd.Count; slotEnd.Add(0); bySlot.Add(new List<double[]>()); }
                slotEnd[k] = s[1];
                bySlot[k].Add(s);
            }
            // אירועים: זמן, ומספר רץ לשבירת שוויון (סדר יציב)
            List<KeyValuePair<double, string>> ev = new List<KeyValuePair<double, string>>();
            for (int k = 0; k < bySlot.Count; k++)
            {
                string n = "drawbox@" + tag + "_s" + k;
                List<double[]> list = bySlot[k];
                for (int i = 0; i < list.Count; i++)
                {
                    double[] s = list[i];
                    ev.Add(new KeyValuePair<double, string>(s[0], string.Format(ic, "{0} x {1}, {0} y {2}, {0} w {3}, {0} h {4}", n, s[2], s[3], s[4], s[5])));
                    double next = i + 1 < list.Count ? list[i + 1][0] : double.MaxValue;
                    if (next > s[1] + 1e-9) ev.Add(new KeyValuePair<double, string>(s[1], n + " x -100000"));
                }
            }
            List<int> order = new List<int>();
            for (int i = 0; i < ev.Count; i++) order.Add(i);
            order.Sort(delegate (int a, int b) { int c = ev[a].Key.CompareTo(ev[b].Key); return c != 0 ? c : a.CompareTo(b); });
            System.Text.StringBuilder chain = new System.Text.StringBuilder();
            for (int f = 0; f * SlotFileLines < order.Count; f++)
            {
                string name = prefix + "_" + tag + "_" + f + ".txt";
                System.Text.StringBuilder file = new System.Text.StringBuilder();
                for (int i = f * SlotFileLines; i < Math.Min(order.Count, (f + 1) * SlotFileLines); i++)
                    file.Append(ev[order[i]].Key.ToString("0.###", ic)).Append(' ').Append(ev[order[i]].Value).Append(";\n");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, name), file.ToString(), new System.Text.UTF8Encoding(false));
                chain.Append("sendcmd=f=").Append(name).Append(',');
            }
            for (int k = 0; k < bySlot.Count; k++)
                chain.Append("drawbox@").Append(tag).Append("_s").Append(k).Append("=x=-100000:y=0:w=2:h=2:color=").Append(color).Append(":t=fill").Append(k + 1 < bySlot.Count ? "," : "");
            return chain.ToString();
        }

        /// <summary>ערך שנע בקו ישר בין נקודות, כביטוי של ffmpeg ב-t (שניות): ``if(lt(t,t1), v0+(v1-v0)*(clip(t,t0,t1)-t0)/(t1-t0), ...)``,
        /// ובסוף ``clip`` לגבולות. לפני הנקודה הראשונה - הערך הראשון; אחרי האחרונה - האחרון.
        /// **עץ מאוזן, לא שרשרת** (0.8.43): ffmpeg מפרש ביטוי עד עומק 100. שרשרת של ``if`` בתוך ``if`` לכל נקודה נכשלה מ-100 נקודות
        /// (״Missing ')' or too many args״) - כל ״מעקב״ ארוך, והצריבה נפלה מיד. נמדד: שרשרת 90 עוברת, 100 לא; עץ - גם 8,000.</summary>
        internal static string PathExpr(List<double> ts, List<double> vs, double lo, double hi)
        {
            CultureInfo ic = CultureInfo.InvariantCulture;
            int n = ts.Count;
            string e = n < 2 ? vs[n - 1].ToString("0.##", ic) : PathTree(ts, vs, 0, n - 1);
            return string.Format(ic, "clip({0},{1:0},{2:0})", e, lo, hi);
        }

        /// <summary>הקטעים <paramref name="lo"/> עד <paramref name="hi"/> (קטע i - בין נקודה i לנקודה i+1): חציה לפי הזמן, ובעלה - קו ישר
        /// בתוך הקטע (``clip`` עוצר אותו בקצוות, אז הראשון מכסה גם את מה שלפני והאחרון את מה שאחרי).</summary>
        private static string PathTree(List<double> ts, List<double> vs, int lo, int hi)
        {
            CultureInfo ic = CultureInfo.InvariantCulture;
            if (hi - lo <= 1)
            {
                double dt = ts[lo + 1] - ts[lo];
                return dt < 1e-6 ? vs[lo + 1].ToString("0.##", ic)
                    : string.Format(ic, "{0:0.##}+({1:0.###})*(clip(t,{2:0.###},{3:0.###})-{2:0.###})/{4:0.###}", vs[lo], vs[lo + 1] - vs[lo], ts[lo], ts[lo + 1], dt);
            }
            int m = (lo + hi) / 2;
            return string.Format(ic, "if(lt(t,{0:0.###}),{1},{2})", ts[m], PathTree(ts, vs, lo, m), PathTree(ts, vs, m, hi));
        }

        /// <summary>״אחד מהתנאים״ - סכום, **כעץ מאוזן עם סוגריים** (0.8.43). ``a+b+c+...`` שטוח הוא עץ בעומק מספר האיברים, ו-ffmpeg נכשל
        /// מ-101 איברים (״Error when evaluating the expression״): ״למצוא פנים״ בסרטון של דקה-שתיים נותן 100-300 חלקי זמן - והצריבה נפלה מיד.
        /// גם ״טשטוש רק כשיש כתובית״ בסרט עם יותר מ-100 כתוביות נפרדות. נמדד: שטוח 100 עובר, 110 לא; מאוזן - גם 5,000.</summary>
        internal static string AnyOf(List<string> terms) { return terms.Count == 0 ? "0" : AnyOf(terms, 0, terms.Count); }

        private static string AnyOf(List<string> t, int lo, int hi)
        {
            if (hi - lo <= 1) return t[lo];
            int m = (lo + hi) / 2;
            return "(" + AnyOf(t, lo, m) + "+" + AnyOf(t, m, hi) + ")";
        }
    }

    /// <summary>חלק זמן עם מלבן קבוע (`BlurZone.Segments`, למסכה).</summary>
    internal struct ZoneSeg
    {
        public RectangleF Area;
        public long From, To;
        public ZoneSeg(RectangleF area, long from, long to) { Area = area; From = from; To = to; }
    }

    /// <summary>נקודה במסלול של אזור שזז: זמן (בזמני הסרט) ומלבן יחסי.</summary>
    internal struct ZoneKey
    {
        public long Ms;
        public RectangleF Area;
        public ZoneKey(long ms, RectangleF area) { Ms = ms; Area = area; }
    }
}
