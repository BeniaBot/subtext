using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SubtitleStudio
{
    /// <summary>**הסיור המודרך (0.9)** - תחנה אחת: מה מסומן במסך, הכותרת וההסבר.</summary>
    internal sealed class TourStop
    {
        public string Id, Title, Body;
        /// <summary>החור ״חי״: לחיצה בתוכו עוברת לחלון (הנגן, ״כתובית חדשה כאן״) - רק על קובץ הדוגמה.</summary>
        public bool Live;
        public TourStop(string id, string title, string body, bool live) { Id = id; Title = title; Body = body; Live = live; }
    }

    /// <summary>מה שבבועה: כותרת, הסבר, ״3 מתוך 10״, הרמקול, ומתג ההקראה (בכניסה בלבד), והכפתורים.</summary>
    internal sealed class TourBubble
    {
        public string Title = "", Body = "", Counter;
        /// <summary>התחנה ומספר התחנות - פס ההתקדמות (נקודות) ליד ״3 מתוך 10״.</summary>
        public int Step, Steps;
        /// <summary>כרטיס הפתיחה (״השער״ - בנימין, 6.12: ״מודרני, מקצועי, מרשים ויוקרתי״): הסמל של התוכנה, הכול ממורכז, הילה מאחור.</summary>
        public bool Hero;
        /// <summary>שורת ״הקראה בקול״ עם מתג - במסך הכניסה (בנימין: ״בברירת מחדל... בלי קול, אבל תופיע שם אפשרות להדליק״).</summary>
        public bool VoiceRow;
        /// <summary>רמקול קטן בפינה - להדליק ולכבות באמצע.</summary>
        public bool VoiceIcon;
        /// <summary>{מזהה, טקסט, סוג}: ״p״ ראשי, ״s״ משני, ״l״ קישור (״יציאה מהסיור״).</summary>
        public readonly List<string[]> Buttons = new List<string[]>();

        public TourBubble Add(string id, string text, string kind) { Buttons.Add(new string[] { id, text, kind }); return this; }
    }

    /// <summary>**קובץ הדוגמה של הסיור - כולו בקוד** (בנימין, 6.12: ״ההדרכה צריכה לעבוד ללא תלות במנועים חיצוניים. כמו שהתוכנה עובדת,
    /// גם ההדרכה תעבוד לבד״). בלי ffmpeg, בלי קובץ זמני ובלי רשת: התמונה מצוירת, פס הקול מחושב מאותה נוסחת ״דיבור״ של צילומי
    /// README (``build\readme-shots.ps1``), והכתוביות - בקטעים שבהם ״מדברים״. הנגן מתקדם לפי שעון (`Engine` בלי תמונה ובלי קול).</summary>
    internal static class TourDemo
    {
        public const long DurationMs = 40000;

        /// <summary>״דיבור״ כשהערך מעל ‎-0.6 - קטעים של כ-3.3 שניות, עם הפסקה של כשנייה ביניהם (כמו ב-readme-shots).</summary>
        private static double Speech(double sec) { return Math.Sin(2 * Math.PI * 0.23 * sec - 1.6); }

        /// <summary>השם שמוצג מעל הנגן.</summary>
        public static string Name { get { return Lang.T("שיעור לדוגמה") + ".mp4"; } }

        /// <summary>מה שהממשק רואה: וידאו עם קול, 1280×720.</summary>
        public static MediaInfo Info()
        {
            MediaInfo mi = new MediaInfo();
            mi.Path = Name;
            mi.DurationSec = DurationMs / 1000.0;
            mi.HasVideo = true;
            mi.HasAudio = true;
            mi.Width = 1280;
            mi.Height = 720;
            mi.Fps = 25;
            mi.FormatName = "demo";
            return mi;
        }

        /// <summary>מה שהנגן מקבל: אותו אורך, **בלי תמונה ובלי קול** - כך הוא לא מפעיל שום תהליך ומתקדם לפי השעון בלבד.</summary>
        public static MediaInfo Silent()
        {
            MediaInfo mi = Info();
            mi.HasVideo = false;
            mi.HasAudio = false;
            return mi;
        }

        public static Waveform Wave()
        {
            int n = (int)(DurationMs / Waveform.PeriodMs);
            Waveform w = new Waveform();
            w.Peak = new byte[n];
            w.Rms = new byte[n];
            Random r = new Random(7);
            for (int i = 0; i < n; i++)
            {
                double t = i * Waveform.PeriodMs / 1000.0;
                double s = Speech(t), a;
                if (s > -0.6)
                {
                    double edge = Math.Min(1.0, (s + 0.6) / 0.3);                          // כניסה ויציאה רכות
                    double syl = 0.3 + 0.7 * Math.Abs(Math.Sin(2 * Math.PI * 2.7 * t));     // הברות
                    a = edge * syl * (0.72 + 0.28 * r.NextDouble());
                }
                else a = 0.025 * r.NextDouble();
                w.Peak[i] = (byte)Math.Min(255, a * 230);
                w.Rms[i] = (byte)Math.Min(255, a * 115);
            }
            w.DurationMs = DurationMs;
            w.Ready = true;
            return w;
        }

        private static string[] Lines()
        {
            return new string[]
            {
                Lang.T("ברוכים הבאים לשיעור"), Lang.T("היום נלמד להוסיף כתוביות"), Lang.T("עוצרים איפה שהדיבור מתחיל"),
                Lang.T("לוחצים על הכפתור הכחול"), Lang.T("והכתובית מופיעה על התמונה"), Lang.T("אפשר גם לתמלל ולתרגם"),
                Lang.T("ובסוף - שומרים וידאו חדש"), Lang.T("הקובץ המקורי לא משתנה"), Lang.T("בהצלחה!"), Lang.T("נתראה בשיעור הבא")
            };
        }

        /// <summary>כתובית לכל קטע ״דיבור״ (כמו ב-readme-shots: ההתחלה מעוגלת לעשירית, והסוף שלוש עשיריות אחרי הדיבור).</summary>
        public static List<Cue> Cues()
        {
            string[] lines = Lines();
            List<Cue> r = new List<Cue>();
            bool inside = false;
            double from = 0;
            for (int i = 0; i <= DurationMs / 10 && r.Count < lines.Length; i++)
            {
                double t = i / 100.0;
                bool on = Speech(t) > -0.6 && i < DurationMs / 10;
                if (on && !inside) { inside = true; from = t; }
                else if (!on && inside)
                {
                    inside = false;
                    long a = (long)Math.Round(Math.Round(from, 1) * 1000), b = (long)Math.Round(Math.Round(t, 1) * 1000) + 300;
                    if (b > DurationMs) b = DurationMs;
                    r.Add(new Cue(a, b, lines[r.Count]));
                }
            }
            return r;
        }

        /// <summary>התמונה: רקע כחול-לילה עם זוהר טורקיז באלכסון (אותה רוח של צילומי README).</summary>
        public static Bitmap Picture(int w, int h)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(9, 18, 34), Color.FromArgb(10, 32, 52), 35f))
                    g.FillRectangle(lg, 0, 0, w, h);
                Glow(g, new RectangleF(-w * 0.15f, -h * 0.05f, w * 0.95f, h * 0.85f), Color.FromArgb(20, 150, 150), 150);
                Glow(g, new RectangleF(w * 0.45f, h * 0.35f, w * 0.75f, h * 0.8f), Color.FromArgb(40, 90, 190), 110);
                Glow(g, new RectangleF(w * 0.2f, h * 0.15f, w * 0.5f, h * 0.45f), Color.FromArgb(70, 200, 190), 70);
            }
            return b;
        }

        private static void Glow(Graphics g, RectangleF r, Color c, int alpha)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(r);
                using (PathGradientBrush pg = new PathGradientBrush(p))
                {
                    pg.CenterColor = Color.FromArgb(alpha, c);
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, c) };
                    g.FillPath(pg, p);
                }
            }
        }
    }

    /// <summary>**הקראה בסיור** - הקול של ווינדוס (`WinVoice`), בלי רשת. כבויה כברירת מחדל; בלי קול לשפת הממשק - אין מתג.
    /// בבדיקות לא משמיעים (הרמקולים של בנימין) - רק זוכרים מה היה נאמר (`LastSaid`).</summary>
    internal static class TourVoice
    {
        private static volatile int _gen;
        private static readonly object _lock = new object();
        private static System.Media.SoundPlayer _player;
        private static int _avail = -1;
        internal static string LastSaid;

        private static string Code { get { return Lang.IsEn ? "en" : "he"; } }

        public static bool Available
        {
            get
            {
                if (_avail < 0)
                {
                    try { _avail = Has(Code) ? 1 : 0; }
                    catch { _avail = 0; }
                }
                return _avail == 1;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Has(string lang)
        {
            foreach (Windows.Media.SpeechSynthesis.VoiceInformation v in Windows.Media.SpeechSynthesis.SpeechSynthesizer.AllVoices)
                if (v.Language.StartsWith(lang, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static byte[] Synth(string text, string lang) { return WinVoice.Synth(text, lang); }

        public static void Say(string text)
        {
            Stop();
            if (string.IsNullOrEmpty(text)) return;
            if (Environment.GetEnvironmentVariable("SUBSTUDIO_TEST") == "1") { LastSaid = text; return; }
            if (!Available) return;
            int gen = _gen;
            string lang = Code;
            Thread th = new Thread(delegate ()
            {
                try
                {
                    byte[] wav = Synth(text, lang);
                    if (wav == null || gen != _gen) return;
                    System.Media.SoundPlayer p = new System.Media.SoundPlayer(new MemoryStream(wav));
                    p.Load();
                    lock (_lock)
                    {
                        if (gen != _gen) { p.Dispose(); return; }
                        _player = p;
                        p.Play();
                    }
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        public static void Stop()
        {
            _gen++;
            lock (_lock)
            {
                if (_player != null)
                {
                    try { _player.Stop(); _player.Dispose(); }
                    catch { }
                    _player = null;
                }
            }
        }
    }

    /// <summary>**השכבה של הסיור** - חלון שקוף (layered, אלפא לכל פיקסל) בדיוק מעל אזור הלקוח של החלון הראשי: מכהה את הכול חוץ
    /// מ״חור״ סביב מה שמסבירים, עם טבעת בצבע ההדגשה, ובועה עם חץ.
    ///
    /// **החור חי:** מה שבתוכו הוא החלון האמיתי (הנגן מתקדם, הכתוביות מתחלפות), ובתחנה ״חיה״ (`TourStop.Live`) האלפא שם אפס -
    /// ווינדוס מעביר את הלחיצות לחלון שמתחת, ואפשר באמת ללחוץ ״▶״ או ״כתובית חדשה כאן״. בשאר התחנות האלפא 1 - לא רואים, אבל
    /// הלחיצה נבלעת. **לא לוקח מיקוד** (``WS_EX_NOACTIVATE``): המקשים מגיעים לחלון הראשי, ו-`MainForm.TourKey` מעביר לכאן
    /// את Enter, החצים ו-Esc.
    ///
    /// **טקסט רק על משטח אטום:** ‏GDI (``TextRenderer``) מאפס את האלפא של מה שהוא כותב על ביטמפ 32 ביט - הבועה מצוירת קודם על 24 ביט
    /// ברקע שלה, ואז נמזגת לשכבה דרך מסלול מעוגל (``TextureBrush``) - פינות חלקות וטקסט חד.</summary>
    internal sealed class TourOverlay : Form
    {
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct BLENDFUNCTION { public byte Op, Flags, Alpha, Format; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        /// <summary>מעל כל חלון אחר של התוכנה - אחרי שהסיור פתח תפריט (`PopupMenu.ShowForTour`), שנפתח מעל השכבה. בלי לקחת מיקוד.</summary>
        public void Raise()
        {
            if (IsDisposed || !IsHandleCreated) return;
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);     // HWND_TOP; SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE
        }

        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);

        /// <summary>**<paramref name="w"/> ממש מתחת לשכבה** - התפריט של הסיור: מעל החלון הראשי ומתחת לעמעום. אחרי מזעור ושחזור ווינדוס השאיר
        /// אותו **מתחת לחלון הראשי** (נמדד בהרצה אמיתית, 7.12: ״גלוי״, במקום הנכון, ולא נראה - החור היה ריק). כבר שם - לא נוגעים.</summary>
        public void KeepBelow(Form w)
        {
            if (IsDisposed || !IsHandleCreated || w == null || w.IsDisposed || !w.IsHandleCreated) return;
            if (GetWindow(Handle, 2) == w.Handle) return;      // GW_HWNDNEXT
            SetWindowPos(w.Handle, Handle, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }

        private sealed class Hit
        {
            public RectangleF R;
            public string Id, Kind;
            public Hit(RectangleF r, string id, string kind) { R = r; Id = id; Kind = kind; }
        }

        private readonly Form _main;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();
        private Bitmap _frame;

        private RectangleF _holeFrom = RectangleF.Empty, _holeTo = RectangleF.Empty;
        private bool _live;
        private long _animAt = -100000, _shownAt, _closeAt = -1;
        private const int AnimMs = 460, RippleMs = 900, FadeInMs = 240, FadeOutMs = 200;

        private TourBubble _bubble;
        private Bitmap _bub, _bubOld;
        private RectangleF _bubRect, _bubRectOld;
        private PointF[] _arrow, _arrowOld;
        private bool _heroOld, _haloDark;
        private Bitmap _halo;
        private List<Hit> _hits = new List<Hit>();
        private string _hover;
        private Action _afterClose;

        /// <summary>לחיצה על כפתור בבועה (המזהה מ-`TourBubble.Add`; ״voice״ - המתג או הרמקול).</summary>
        public event Action<string> Clicked;

        /// <summary>ההקראה דולקת - מצויר במתג וברמקול.</summary>
        public bool VoiceOn;

        // ---- לבדיקות ----
        internal RectangleF HoleNow, BubbleNow;
        internal bool HoleLive { get { return _live; } }

        /// <summary>באמצע גלישה, הופעה או דעיכה - `Snap` מחכה (אחרת היה קוטע את הגלישה באמצע).</summary>
        public bool Busy { get { return !Anim.Off && (Now - _animAt < AnimMs || Now - _shownAt < FadeInMs || _closeAt >= 0); } }
        internal Bitmap LastFrame { get { return _frame; } }

        public TourOverlay(Form main)
        {
            _main = main;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Text = "Subtext tour";
            _timer.Interval = 15;
            _timer.Tick += delegate { OnFrame(); };
            Bounds = _main.RectangleToScreen(_main.ClientRectangle);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x08000000 | 0x80;     // WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }     // WM_MOUSEACTIVATE ← MA_NOACTIVATE
            base.WndProc(ref m);
        }

        private static float S(double v) { return Theme.S(v); }
        private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }

        private long Now { get { return _clock.ElapsedMilliseconds; } }

        public void Begin()
        {
            _shownAt = Now;
            Show(_main);
            Follow();
            Kick();
        }

        /// <summary>החלון הראשי זז או שינה גודל - השכבה הולכת איתו.</summary>
        public void Follow()
        {
            if (IsDisposed) return;
            Rectangle r = _main.RectangleToScreen(_main.ClientRectangle);
            bool resized = Bounds.Size != r.Size;
            if (Bounds != r) Bounds = r;
            if (resized) LayoutBubble(_holeTo);     // הבועה נשארת בתוך החלון גם כשהוא קטן
            Render();
        }

        /// <summary>לתחנה חדשה: החור גולש מהמקום הנוכחי אל <paramref name="target"/> (ריק = הכול מוחשך, הבועה באמצע).</summary>
        public void Go(RectangleF target, TourBubble bubble, bool live)
        {
            RectangleF from = CurrentHole();
            if (_bub != null && !Anim.Off) { if (_bubOld != null) _bubOld.Dispose(); _bubOld = _bub; _bubRectOld = _bubRect; _arrowOld = _arrow; _heroOld = _bubble != null && _bubble.Hero; }
            else if (_bub != null) _bub.Dispose();
            _bub = null;
            _holeFrom = from;
            _holeTo = Pad(target);
            _live = live;
            _bubble = bubble;
            _hover = null;
            _animAt = Now;
            LayoutBubble(_holeTo);
            Kick();
        }

        /// <summary>אותה תחנה, מקום חדש (פריסה מחדש של החלון) - בלי גלישה.</summary>
        public void Snap(RectangleF target)
        {
            RectangleF t = Pad(target);
            if (t == _holeTo && _bub != null) return;
            _holeFrom = _holeTo = t;
            _animAt = Now - AnimMs - RippleMs;
            LayoutBubble(_holeTo);
            Render();
        }

        /// <summary>הבועה של התחנה הנוכחית מחדש (המתג של הקול השתנה).</summary>
        public void Refresh(TourBubble bubble)
        {
            _bubble = bubble;
            LayoutBubble(_holeTo);
            Render();
        }

        public void FadeOut(Action after)
        {
            _afterClose = after;
            TourVoice.Stop();
            if (Anim.Off || !Visible) { Finish(); return; }
            _closeAt = Now;
            Kick();
        }

        private void Finish()
        {
            _timer.Stop();
            Action a = _afterClose;
            _afterClose = null;
            if (!IsDisposed) { Hide(); Close(); Dispose(); }
            if (a != null) a();
        }

        private void Kick()
        {
            Render();
            if (!Anim.Off && !_timer.Enabled) _timer.Start();
        }

        private void OnFrame()
        {
            if (IsDisposed) { _timer.Stop(); return; }
            long now = Now;
            if (_closeAt >= 0 && now - _closeAt >= FadeOutMs) { Finish(); return; }
            Render();
            bool busy = now - _animAt < AnimMs + RippleMs || now - _shownAt < FadeInMs || _closeAt >= 0;
            if (!busy) _timer.Stop();
        }

        private RectangleF Pad(RectangleF r)
        {
            if (r.IsEmpty) return r;
            r.Inflate(S(6), S(6));
            return r;
        }

        private float Progress { get { return Anim.Off ? 1f : Clamp01((Now - _animAt) / (float)AnimMs); } }

        private static float EaseInOut(float t) { return t < 0.5f ? 4 * t * t * t : 1 - (float)Math.Pow(-2 * t + 2, 3) / 2; }

        private RectangleF FullHole()
        {
            Size cs = _main.ClientSize;
            return new RectangleF(-S(80), -S(80), cs.Width + S(160), cs.Height + S(160));
        }

        private RectangleF CurrentHole()
        {
            if (_holeFrom.IsEmpty && _holeTo.IsEmpty) return RectangleF.Empty;
            float e = EaseInOut(Progress);
            RectangleF a = _holeFrom.IsEmpty ? FullHole() : _holeFrom, b = _holeTo.IsEmpty ? FullHole() : _holeTo;
            if (_holeTo.IsEmpty && e >= 1f) return RectangleF.Empty;
            return new RectangleF(a.X + (b.X - a.X) * e, a.Y + (b.Y - a.Y) * e, a.Width + (b.Width - a.Width) * e, a.Height + (b.Height - a.Height) * e);
        }

        // ---------- הבועה ----------

        private void LayoutBubble(RectangleF hole)
        {
            if (_bubble == null) return;
            Size cs = _main.ClientSize;
            // אין מקום מסביב למסומן (חלון קטן) - קודם בועה צרה יותר, ורק אם גם היא לא נכנסת - בתוך המסומן
            float[] widths = _bubble.Hero ? new float[] { S(440), S(372), S(310) } : new float[] { S(372), S(310), S(260) };
            for (int i = 0; i < widths.Length; i++)
            {
                int w = (int)Math.Min(widths[i], cs.Width - S(28));
                List<Hit> hits;
                Bitmap b = RenderBubble(_bubble, w, out hits);
                PointF[] arrow;
                RectangleF r = Place(hole, b.Size, cs, out arrow);
                bool last = i == widths.Length - 1 || hole.IsEmpty || arrow != null;
                if (!last) { b.Dispose(); continue; }
                if (_bub != null) _bub.Dispose();
                _bub = b;
                _hits = hits;
                _bubRect = r;
                _arrow = arrow;
                return;
            }
        }

        private RectangleF Place(RectangleF t, Size bs, Size cs, out PointF[] arrow)
        {
            float m = S(14), gap = S(10), ar = S(10);
            arrow = null;
            if (t.IsEmpty) return new RectangleF((cs.Width - bs.Width) / 2, (cs.Height - bs.Height) / 2, bs.Width, bs.Height);
            float cx = t.X + t.Width / 2f, cy = t.Y + t.Height / 2f;
            float x = Math.Max(m, Math.Min(cs.Width - bs.Width - m, cx - bs.Width / 2f));
            float y = Math.Max(m, Math.Min(cs.Height - bs.Height - m, cy - bs.Height / 2f));
            RectangleF below = new RectangleF(x, t.Bottom + gap + ar, bs.Width, bs.Height);
            RectangleF above = new RectangleF(x, t.Top - gap - ar - bs.Height, bs.Width, bs.Height);
            RectangleF left = new RectangleF(t.Left - gap - ar - bs.Width, y, bs.Width, bs.Height);
            RectangleF right = new RectangleF(t.Right + gap + ar, y, bs.Width, bs.Height);
            bool tall = t.Height > cs.Height * 0.4f;
            bool roomLeft = t.Left > cs.Width - t.Right;
            RectangleF side1 = roomLeft ? left : right, side2 = roomLeft ? right : left;
            RectangleF[] order = tall ? new RectangleF[] { side1, side2, below, above } : new RectangleF[] { below, above, side1, side2 };
            RectangleF area = new RectangleF(m, m, cs.Width - 2 * m, cs.Height - 2 * m);
            foreach (RectangleF c0 in order)
            {
                if (!area.Contains(c0)) continue;
                RectangleF c = new RectangleF((float)Math.Round(c0.X), (float)Math.Round(c0.Y), c0.Width, c0.Height);
                arrow = Arrow(c, t, ar);
                return c;
            }
            // אין מקום מסביב (מסך קטן מאוד) - בתוך המסומן, למטה
            return new RectangleF((float)Math.Round(x), (float)Math.Round(Math.Max(m, Math.Min(cs.Height - bs.Height - m, t.Bottom - bs.Height - m))), bs.Width, bs.Height);
        }

        /// <summary>חץ מהשפה של הבועה אל המסומן: הקודקוד על הקו הישר למרכז, הבסיס קצת בתוך הבועה (מכסה את הקו שלה).</summary>
        private PointF[] Arrow(RectangleF b, RectangleF t, float ar)
        {
            float half = S(9), inset = S(1.5);
            float cx = Math.Max(b.Left + S(26), Math.Min(b.Right - S(26), t.X + t.Width / 2f));
            float cy = Math.Max(b.Top + S(22), Math.Min(b.Bottom - S(22), t.Y + t.Height / 2f));
            if (b.Top >= t.Bottom) return new PointF[] { new PointF(cx, b.Top - ar), new PointF(cx - half, b.Top + inset), new PointF(cx + half, b.Top + inset) };
            if (b.Bottom <= t.Top) return new PointF[] { new PointF(cx, b.Bottom + ar), new PointF(cx + half, b.Bottom - inset), new PointF(cx - half, b.Bottom - inset) };
            if (b.Right <= t.Left) return new PointF[] { new PointF(b.Right + ar, cy), new PointF(b.Right - inset, cy - half), new PointF(b.Right - inset, cy + half) };
            return new PointF[] { new PointF(b.Left - ar, cy), new PointF(b.Left + inset, cy + half), new PointF(b.Left + inset, cy - half) };
        }

        private static StringFormat Wrap()
        {
            StringFormat f = new StringFormat(Lang.Rtl ? Theme.SfRtl : Theme.SfNear);
            f.FormatFlags &= ~StringFormatFlags.NoWrap;
            f.LineAlignment = StringAlignment.Near;
            f.Trimming = StringTrimming.None;
            return f;
        }

        private static int Measure(Graphics g, string s, Font f, int width)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            TextFormatFlags fl = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            if (Lang.Rtl) fl |= TextFormatFlags.RightToLeft;
            return TextRenderer.MeasureText(g, s, f, new Size(width, 100000), fl).Height;
        }

        private static int TextW(Graphics g, string s, Font f)
        {
            return TextRenderer.MeasureText(g, s, f, new Size(100000, 1000), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        }

        /// <summary>מלבן בקואורדינטות של ״עברית״ (משמאל לימין על המסך) ← המקום האמיתי: באנגלית הכול מתהפך.</summary>
        private static RectangleF Lead(float w, RectangleF r) { return Lang.Rtl ? r : new RectangleF(w - r.Right, r.Y, r.Width, r.Height); }

        // ---- המשטח של הבועה: מעבר עדין מלמעלה למטה, וקו מתאר שמואר למעלה (כמו `Surface.Raised` של הכפתורים) ----
        private static Color BubbleTop { get { return Theme.Dark ? Theme.Mix(Theme.Panel, Color.White, 0.045f) : Theme.Panel; } }
        private static Color BubbleBottom { get { return Theme.Dark ? Theme.Mix(Theme.Panel, Color.Black, 0.12f) : Theme.Mix(Theme.Panel, Color.Black, 0.03f); } }
        private static Color RimTop { get { return Theme.Dark ? Color.FromArgb(38, 255, 255, 255) : Color.FromArgb(22, 0, 0, 0); } }
        private static Color RimBottom { get { return Theme.Dark ? Color.FromArgb(12, 255, 255, 255) : Color.FromArgb(46, 0, 0, 0); } }
        private static float Radius { get { return S(16); } }

        private static float BtnW(Graphics g, string text, Font f, bool hero)
        {
            return Math.Max(S(hero ? 116 : 88), TextW(g, text, f) + S(hero ? 44 : 30));
        }

        private static StringFormat WrapCenter()
        {
            StringFormat f = new StringFormat(Theme.SfCenter);
            f.FormatFlags &= ~StringFormatFlags.NoWrap;
            f.LineAlignment = StringAlignment.Near;
            f.Trimming = StringTrimming.None;
            return f;
        }

        private Bitmap RenderBubble(TourBubble b, int w, out List<Hit> hits)
        {
            hits = new List<Hit>();
            bool hero = b.Hero;
            int P = (int)S(hero ? 26 : 18);
            int iw = w - 2 * P;
            Font tf = hero ? Theme.F(15.5f, FontStyle.Bold) : Theme.F(12.5f, FontStyle.Bold), bf = Theme.Ui, sf = Theme.SmallBold, btnF = Theme.UiBold;
            int headH = 0, th, bh, btnH = (int)S(hero ? 40 : 36), bodyW = iw;
            int emblem = hero ? (int)S(58) : 0, emblemTop = 0;
            bool hasLink = false, linkRow = false;
            string voiceLabel = Lang.T("הקראה בקול");
            using (Bitmap tmp = new Bitmap(1, 1))
            using (Graphics mg = Graphics.FromImage(tmp))
            {
                mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;   // מודדים באותה איכות שמציירים (למטה)
                if (b.Counter != null || b.VoiceIcon || b.VoiceRow) headH = (int)S(24);
                th = Measure(mg, b.Title, tf, iw);
                bh = Measure(mg, b.Body, bf, iw);
                // בכרטיס הפתיחה (ממורכז) - שורות מאוזנות: הרוחב הצר ביותר שעדיין נותן אותו מספר שורות (בלי מילה יתומה בסוף)
                if (hero && bh > 0)
                    for (int tw = iw - (int)S(8); tw > iw * 0.6f; tw -= (int)S(8))
                    {
                        if (Measure(mg, b.Body, bf, tw) != bh) break;
                        bodyW = tw;
                    }
                // בועה צרה (חלון קטן, אנגלית): הקישור ״יציאה״ יורד לשורה משלו במקום להידחס על הכפתורים; בכרטיס הפתיחה - תמיד שורה משלו
                float need = 0;
                foreach (string[] bt in b.Buttons)
                    if (bt[2] == "l") { need += TextW(mg, bt[1], Theme.Ui) + S(16) + S(12); hasLink = true; }
                    else need += BtnW(mg, bt[1], btnF, hero) + S(8);
                linkRow = hasLink && (hero || need > iw + S(8));
                if (hero)
                {
                    // הסמל באמצע, ״הקראה בקול״ בפינה - הסמל יורד מתחתיו רק כשאין מקום ביניהם
                    float voiceW = b.VoiceRow ? TextW(mg, voiceLabel, Theme.Small) + S(15) + S(20) : 0;
                    bool clash = b.VoiceRow && P - S(6) + voiceW + S(8) > (w - emblem) / 2f;
                    emblemTop = (int)(clash ? S(14) + headH + S(6) : S(24));
                }
            }
            int h = hero
                ? emblemTop + emblem + (int)S(18) + th + (bh > 0 ? (int)S(10) + bh : 0) + (b.Buttons.Count > 0 ? (int)S(24) + btnH : 0) + (linkRow ? (int)S(34) : 0) + P
                : P + (headH > 0 ? headH + (int)S(6) : 0) + th + (bh > 0 ? (int)S(8) + bh : 0) + (b.Buttons.Count > 0 ? (int)S(20) + btnH : 0) + (linkRow ? (int)S(32) : 0) + P;

            using (Bitmap content = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                // **במאגר של GDI, לא ישר על התמונה** (6.12): ‏TextRenderer על Graphics של Bitmap כותב דרך DC זמני, והאותיות הוחלקו מול רקע
                // שחור - שוליים אפורים סביב ״הבא״ הלבן. ‏BufferedGraphics הוא DIB אמיתי עם מה שכבר צויר (כמו כל פקד בתוכנה), ומועתק לתמונה בסוף.
                using (BufferedGraphicsContext bctx = new BufferedGraphicsContext())
                using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
                using (BufferedGraphics buf = bctx.Allocate(screen, new Rectangle(0, 0, w, h)))
                {
                    Graphics g = buf.Graphics;
                    using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(0, -1, w, h + 2), BubbleTop, BubbleBottom, LinearGradientMode.Vertical))
                        g.FillRectangle(lg, 0, 0, w, h);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    // **החלקה אפורה, לא ClearType** (בנימין, 6.12: ״במילה ׳הבא׳ יש הצללה מוזרה וקווים שחורים״). ‏TextRenderer לוקח את
                    // איכות הגופן מה-Hint הזה; ClearType בתמונה מחוץ למסך, שעוברת לשכבה, השאיר שוליים צבעוניים וכהים סביב טקסט לבן.
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    float y = hero ? S(14) : P;
                    StringFormat wrap = hero ? WrapCenter() : Wrap();
                    if (headH > 0)
                    {
                        if (b.Counter != null) DrawProgress(g, b, w, P, y, headH, sf);
                        if (b.VoiceIcon)
                        {
                            RectangleF vr = Lead(w, new RectangleF(P - S(6), y - S(3), S(30), S(30)));
                            bool hot = _hover == "voice";
                            if (hot) Theme.FillRound(g, vr, S(8), Theme.Hover);
                            RectangleF ic = vr;
                            ic.Inflate(-S(6), -S(6));
                            Icons.Draw(g, VoiceOn ? Ico.Speaker : Ico.SpeakerOff, ic, VoiceOn ? Theme.Accent : Theme.TextDim);
                            hits.Add(new Hit(vr, "voice", "i"));
                        }
                        if (b.VoiceRow)
                        {
                            // בנימין (6.12): ״לא יותר מסימון קטן בצד״ - הקול של ווינדוס רובוטי, ההצעה לא צריכה לבלוט
                            float box = S(15), lw = TextW(g, voiceLabel, Theme.Small);
                            RectangleF vr = Lead(w, new RectangleF(P - S(6), y - S(2), box + lw + S(20), S(26)));
                            bool hot = _hover == "voice";
                            if (hot) Theme.FillRound(g, vr, S(7), Theme.Hover);
                            float bx = Lang.Rtl ? vr.Right - S(6) - box : vr.Left + S(6);
                            RectangleF br = new RectangleF(bx, vr.Y + (vr.Height - box) / 2f, box, box);
                            if (VoiceOn)
                            {
                                Theme.FillRound(g, br, S(4), Theme.Accent);
                                RectangleF ck = br; ck.Inflate(-S(2), -S(2));
                                Icons.Draw(g, Ico.Check, ck, Color.White, 2.2f);
                            }
                            else Theme.DrawRound(g, br, S(4), hot ? Theme.Text : Theme.TextDim, 1.3f);
                            RectangleF lr = Lang.Rtl ? new RectangleF(vr.Left + S(4), vr.Y, br.Left - vr.Left - S(8), vr.Height)
                                                     : new RectangleF(br.Right + S(4), vr.Y, vr.Right - br.Right - S(8), vr.Height);
                            Theme.Str(g, voiceLabel, Theme.Small, hot ? Theme.Text : Theme.TextDim, lr, Lang.Rtl ? Theme.SfRtl : Theme.SfNear);
                            hits.Add(new Hit(vr, "voice", "v"));
                        }
                        if (!hero) y += headH + S(6);
                    }
                    if (hero)
                    {
                        // הסמל של התוכנה, עם הילה רכה בצבעים שלו
                        RectangleF em = new RectangleF((w - emblem) / 2f, emblemTop, emblem, emblem);
                        RectangleF halo = em;
                        halo.Inflate(S(22), S(18));
                        using (GraphicsPath hp = new GraphicsPath())
                        {
                            hp.AddEllipse(halo);
                            using (PathGradientBrush pg = new PathGradientBrush(hp))
                            {
                                pg.CenterColor = Color.FromArgb(Theme.Dark ? 86 : 60, Theme.Mix(Theme.Accent, Theme.Purple, 0.4f));
                                pg.SurroundColors = new Color[] { Color.FromArgb(0, Theme.Accent) };
                                g.FillPath(pg, hp);
                            }
                        }
                        AppIcon.Draw(g, em);
                        y = emblemTop + emblem + S(18);
                    }
                    Theme.Str(g, b.Title, tf, Theme.Text, new RectangleF(P, y, iw, th + S(2)), wrap);
                    y += th;
                    if (bh > 0)
                    {
                        y += S(hero ? 10 : 8);
                        Theme.Str(g, b.Body, bf, Theme.Mix(Theme.Text, Theme.TextDim, 0.35f), new RectangleF(P + (iw - bodyW) / 2f, y, bodyW, bh + S(2)), wrap);
                        y += bh;
                    }
                    if (b.Buttons.Count > 0)
                    {
                        y += S(hero ? 24 : 20);
                        // **הראשי משמאל** (בעברית) - כמו ``Dlg.Buttons`` בכל החלונות: ״אישור״ משמאל, ״ביטול״ מימין לו; קישור ״יציאה״ בקצה השני.
                        // בכרטיס הפתיחה - הקבוצה באמצע, והקישור בשורה משלו מתחתיה
                        float gap = S(hero ? 10 : 8), total = 0;
                        foreach (string[] bt in b.Buttons)
                            if (bt[2] != "l") total += (total > 0 ? gap : 0) + BtnW(g, bt[1], btnF, hero);
                        float x = hero ? (float)Math.Round((w - total) / 2f) : P;
                        foreach (string[] bt in b.Buttons)
                        {
                            if (bt[2] == "l") continue;
                            float bw = BtnW(g, bt[1], btnF, hero);
                            RectangleF r = Lead(w, new RectangleF(x, y, bw, btnH));
                            bool hot = _hover == bt[0];
                            if (bt[2] == "p")
                            {
                                Surface.Accent(g, r, S(10), Theme.Accent, hot ? 1f : 0f, 0f);
                                Theme.Str(g, bt[1], btnF, Color.White, r, Theme.SfCenter);
                            }
                            else
                            {
                                Surface.Raised(g, r, S(10), Theme.PanelAlt, hot ? 1f : 0f, 0f, 1f);
                                Theme.Str(g, bt[1], btnF, Theme.Text, r, Theme.SfCenter);
                            }
                            hits.Add(new Hit(r, bt[0], bt[2]));
                            x += bw + gap;
                        }
                        foreach (string[] bt in b.Buttons)
                        {
                            if (bt[2] != "l") continue;
                            float lw = TextW(g, bt[1], Theme.Ui) + S(16);
                            RectangleF r = hero ? new RectangleF((float)Math.Round((w - lw) / 2f), y + btnH + S(4), lw, S(30))
                                         : Lead(w, linkRow ? new RectangleF(w - P - lw + S(8), y + btnH + S(2), lw, S(30))
                                                           : new RectangleF(w - P - lw + S(8), y, lw, btnH));
                            bool hot = _hover == bt[0];
                            Theme.Str(g, bt[1], Theme.Ui, hot ? Theme.Text : Theme.TextDim, r, Theme.SfCenter);
                            if (hot)
                                using (Pen up = new Pen(Theme.TextDim, 1f))
                                    g.DrawLine(up, r.Left + S(8), r.Bottom - S(9), r.Right - S(8), r.Bottom - S(9));
                            hits.Add(new Hit(r, bt[0], "l"));
                        }
                    }
                    using (Graphics cg = Graphics.FromImage(content)) buf.Render(cg);
                }
                Bitmap outB = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(outB))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    RectangleF all = new RectangleF(0, 0, w, h);
                    using (TextureBrush tb = new TextureBrush(content))
                    using (GraphicsPath p = Theme.RoundRect(all, Radius))
                    {
                        g.FillPath(tb, p);
                        if (hero)
                        {
                            // קו אור בצבעי הסמל לאורך השפה העליונה
                            g.SetClip(p);
                            using (LinearGradientBrush lg = new LinearGradientBrush(new RectangleF(-1, 0, w + 2, S(3)), Theme.Accent, Theme.Purple, LinearGradientMode.Horizontal))
                                g.FillRectangle(lg, 0, 0, w, S(2.5));
                            g.ResetClip();
                        }
                    }
                    Surface.Rim(g, all, Radius, RimTop, RimBottom);
                }
                return outB;
            }
        }

        /// <summary>״3 מתוך 10״ ונקודות ההתקדמות לפניו, בכיוון הקריאה (התחנה הנוכחית - גלולה ארוכה). בבועה צרה - רק הטקסט.</summary>
        private void DrawProgress(Graphics g, TourBubble b, int w, int P, float y, int headH, Font sf)
        {
            float textW = TextW(g, b.Counter, sf) + S(8);
            float dotW = S(7), curW = S(20), dotH = S(5), gap = S(4);
            int n = b.Steps;
            float dotsW = n > 1 ? (n - 1) * (dotW + gap) + curW : 0;
            bool dots = n > 1 && b.Step >= 1 && dotsW + S(12) + textW <= w - 2 * P - S(34);
            float xc = w - P;
            Theme.Str(g, b.Counter, sf, dots ? Theme.TextDim : Theme.Accent, Lead(w, new RectangleF(xc - textW, y, textW, headH)), Lang.Rtl ? Theme.SfRtl : Theme.SfNear);
            if (!dots) return;
            xc -= textW - S(8) + S(12);
            Color track = Theme.Dark ? Theme.Mix(BubbleTop, Color.White, 0.13f) : Theme.Mix(BubbleTop, Color.Black, 0.12f);
            for (int k = 1; k <= n; k++)
            {
                float dw = k == b.Step ? curW : dotW;
                RectangleF d = Lead(w, new RectangleF(xc - dw, y + (headH - dotH) / 2f, dw, dotH));
                Color c = k == b.Step ? Theme.Accent : k < b.Step ? Theme.Mix(Theme.Accent, BubbleTop, 0.45f) : track;
                Theme.FillRound(g, d, dotH / 2f, c);
                xc -= dw + gap;
            }
        }

        // ---------- ציור ----------

        private Color Dim { get { return Theme.Dark ? Color.FromArgb(168, 5, 7, 11) : Color.FromArgb(132, 12, 16, 24); } }

        private void Render()
        {
            if (IsDisposed || !IsHandleCreated) return;
            Size cs = _main.ClientSize;
            if (cs.Width < 20 || cs.Height < 20) return;
            if (_frame == null || _frame.Size != cs)
            {
                if (_frame != null) _frame.Dispose();
                _frame = new Bitmap(cs.Width, cs.Height, PixelFormat.Format32bppArgb);
            }
            long now = Now;
            float k = Progress;
            RectangleF hole = CurrentHole();
            HoleNow = hole;
            float rad = S(12);
            using (Graphics g = Graphics.FromImage(_frame))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.Clear(Color.Transparent);
                g.CompositingMode = CompositingMode.SourceOver;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (GraphicsPath dim = new GraphicsPath(FillMode.Alternate))
                {
                    dim.AddRectangle(new RectangleF(0, 0, cs.Width, cs.Height));
                    if (!hole.IsEmpty) using (GraphicsPath hp = Theme.RoundRect(hole, rad)) dim.AddPath(hp, false);
                    using (SolidBrush br = new SolidBrush(Dim)) g.FillPath(br, dim);
                }
                bool small = !hole.IsEmpty && hole.Width < cs.Width && hole.Height < cs.Height;
                if (!hole.IsEmpty)
                {
                    using (GraphicsPath hp = Theme.RoundRect(hole, rad))
                    {
                        // החור ״סגור״ (אלפא 1 - לא רואים, הלחיצה לא עוברת) חוץ מבתחנה חיה שהגיעה למקומה
                        if (!_live || k < 1f)
                            using (SolidBrush b1 = new SolidBrush(Color.FromArgb(1, 0, 0, 0))) g.FillPath(b1, hp);
                        if (small)
                        {
                            g.SetClip(hp, CombineMode.Exclude);
                            for (int i = 4; i >= 1; i--)
                                using (Pen p = new Pen(Color.FromArgb(13 * (5 - i), Theme.Accent), S(2) + i * S(4))) g.DrawPath(p, hp);
                            // אדווה אחת אחרי שהגיע - העין מוצאת את המקום
                            float rp = Anim.Off ? 1f : Clamp01((now - _animAt - AnimMs) / (float)RippleMs);
                            if (rp > 0f && rp < 1f)
                            {
                                RectangleF rr = hole;
                                rr.Inflate(S(3) + rp * S(18), S(3) + rp * S(18));
                                using (GraphicsPath rpth = Theme.RoundRect(rr, rad + rp * S(18)))
                                using (Pen p = new Pen(Color.FromArgb((int)(150 * (1f - rp) * (1f - rp)), Theme.Accent), S(2)))
                                    g.DrawPath(p, rpth);
                            }
                            g.ResetClip();
                            using (Pen p = new Pen(Theme.Accent, S(2))) g.DrawPath(p, hp);
                        }
                    }
                }
                if (_bubOld != null && !Anim.Off)
                {
                    float oa = 1f - Clamp01(k / 0.3f);
                    if (oa > 0.01f) { if (_heroOld) Halo(g, _bubRectOld, oa); DrawBubble(g, _bubOld, _bubRectOld, _arrowOld, oa, 0); }
                    else { _bubOld.Dispose(); _bubOld = null; }
                }
                float na = Anim.Off ? 1f : Clamp01((k - 0.55f) / 0.45f);
                if (_bub != null && _bubble != null && _bubble.Hero) Halo(g, _bubRect, na);
                if (_bub != null) DrawBubble(g, _bub, _bubRect, _arrow, na, S(8) * (1f - na));
                BubbleNow = _bubRect;
            }
            float all = 1f;
            if (!Anim.Off)
            {
                all = Clamp01((now - _shownAt) / (float)FadeInMs);
                if (_closeAt >= 0) all = Math.Min(all, 1f - Clamp01((now - _closeAt) / (float)FadeOutMs));
            }
            Push(_frame, (byte)(255 * all));
        }

        /// <summary>הילה רכה בצבעי הסמל מאחורי כרטיס הפתיחה - האור של ״השער״ על המסך המוחשך. **מצוירת פעם אחת עם פיזור**
        /// (רעש של חצי דרגה באלפא): מעבר של 60 דרגות על מאות פיקסלים ב-`PathGradientBrush` יצא ״טבעות״ שנראות על הרקע הכהה.</summary>
        private void Halo(Graphics g, RectangleF r, float alpha)
        {
            if (alpha <= 0.01f || r.Width < 4) return;
            int hw = (int)(r.Width * 1.9f), hh = (int)(r.Height * 2.2f);
            if (_halo == null || _halo.Width != hw || _halo.Height != hh || _haloDark != Theme.Dark)
            {
                if (_halo != null) _halo.Dispose();
                _halo = HaloBitmap(hw, hh);
                _haloDark = Theme.Dark;
            }
            Rectangle at = new Rectangle((int)Math.Round(r.X + r.Width / 2f - hw / 2f), (int)Math.Round(r.Y + r.Height / 2f - hh / 2f), hw, hh);
            if (alpha >= 0.999f) { g.DrawImage(_halo, at); return; }
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix33 = alpha;
                ia.SetColorMatrix(cm);
                g.DrawImage(_halo, at, 0, 0, hw, hh, GraphicsUnit.Pixel, ia);
            }
        }

        private static Bitmap HaloBitmap(int w, int h)
        {
            Color c = Theme.Mix(Theme.Accent, Theme.Purple, 0.35f);
            float top = Theme.Dark ? 64f : 50f;
            int[] px = new int[w * h];
            Random rnd = new Random(7);
            int rgb = (c.R << 16) | (c.G << 8) | c.B;
            for (int y = 0; y < h; y++)
            {
                float dy = (y + 0.5f - h / 2f) / (h / 2f);
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - w / 2f) / (w / 2f), d = dx * dx + dy * dy;
                    if (d >= 1f) continue;
                    float f = 1f - (float)Math.Sqrt(d);
                    int a = (int)Math.Floor(top * f * f + (float)rnd.NextDouble());
                    if (a > 0) px[y * w + x] = (Math.Min(255, a) << 24) | rgb;
                }
            }
            Bitmap bm = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData bd = bm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { for (int y = 0; y < h; y++) Marshal.Copy(px, y * w, bd.Scan0 + y * bd.Stride, w); }
            finally { bm.UnlockBits(bd); }
            return bm;
        }

        private void DrawBubble(Graphics g, Bitmap bmp, RectangleF r, PointF[] arrow, float alpha, float dy)
        {
            if (bmp == null || alpha <= 0.01f) return;
            // צבע החץ - מהבועה עצמה, ליד הבסיס שלו (הרקע מדורג: למעלה בהיר יותר מלמטה)
            Color fill = Theme.Panel;
            float edgeAt = 0.5f;
            if (arrow != null)
            {
                PointF m = new PointF((arrow[1].X + arrow[2].X) / 2f, (arrow[1].Y + arrow[2].Y) / 2f);
                float vx = m.X - arrow[0].X, vy = m.Y - arrow[0].Y, len = Math.Max(0.01f, (float)Math.Sqrt(vx * vx + vy * vy));
                int sx = (int)Math.Round(m.X + vx / len * S(3) - r.X), sy = (int)Math.Round(m.Y + vy / len * S(3) - r.Y);
                sx = Math.Max(0, Math.Min(bmp.Width - 1, sx));
                sy = Math.Max(0, Math.Min(bmp.Height - 1, sy));
                Color c = bmp.GetPixel(sx, sy);
                if (c.A > 250) fill = Color.FromArgb(255, c);
                edgeAt = sy / (float)Math.Max(1, bmp.Height - 1);
            }
            r.Offset(0, dy);
            // צל רך ועמוק: שש שכבות שקופות, מתרחבות ויורדות קצת
            for (int i = 6; i >= 1; i--)
            {
                RectangleF sh = r;
                sh.Inflate(i * S(2.4), i * S(2.4));
                sh.Offset(0, S(4) + i * S(0.6));
                Theme.FillRound(g, sh, Radius + i * S(2.4), Color.FromArgb((int)(alpha * (Theme.Dark ? 20 : 12) / i), 0, 0, 0));
            }
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix33 = alpha;
                ia.SetColorMatrix(cm);
                g.DrawImage(bmp, new Rectangle((int)Math.Round(r.X), (int)Math.Round(r.Y), bmp.Width, bmp.Height), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, ia);
            }
            if (arrow != null)
            {
                PointF[] a = new PointF[arrow.Length];
                for (int i = 0; i < a.Length; i++) a[i] = new PointF(arrow[i].X, arrow[i].Y + dy);
                Color edge = Theme.Dark ? Theme.Mix(fill, Color.White, 0.15f - 0.10f * edgeAt) : Theme.Mix(fill, Color.Black, 0.09f + 0.09f * edgeAt);
                using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(255 * alpha), fill))) g.FillPolygon(b, a);
                using (Pen p = new Pen(Color.FromArgb((int)(255 * alpha), edge), 1f))
                {
                    g.DrawLine(p, a[1], a[0]);
                    g.DrawLine(p, a[0], a[2]);
                }
            }
        }

        private void Push(Bitmap bmp, byte alpha)
        {
            if (!IsHandleCreated || IsDisposed) return;
            IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen), hb = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hb = bmp.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(mem, hb);
                SIZE sz = new SIZE();
                sz.W = bmp.Width; sz.H = bmp.Height;
                POINT src = new POINT();
                Rectangle at = _main.RectangleToScreen(_main.ClientRectangle);
                POINT dst = new POINT();
                dst.X = at.X; dst.Y = at.Y;
                BLENDFUNCTION bf = new BLENDFUNCTION();
                bf.Op = 0; bf.Flags = 0; bf.Alpha = alpha; bf.Format = 1;     // AC_SRC_OVER, AC_SRC_ALPHA
                UpdateLayeredWindow(Handle, screen, ref dst, ref sz, mem, ref src, 0, ref bf, 2);     // ULW_ALPHA
            }
            catch { }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(mem, old);
                if (hb != IntPtr.Zero) DeleteObject(hb);
                DeleteDC(mem);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }

        // ---------- עכבר ----------

        private Hit HitAt(Point p)
        {
            if (_bub == null || Progress < 1f) return null;
            float lx = p.X - _bubRect.X, ly = p.Y - _bubRect.Y;
            foreach (Hit h in _hits) if (h.R.Contains(lx, ly)) return h;
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Hit h = HitAt(e.Location);
            string id = h != null ? h.Id : null;
            Cursor = h != null ? Cursors.Hand : Cursors.Default;
            if (id != _hover) { _hover = id; LayoutBubble(_holeTo); Render(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != null) { _hover = null; LayoutBubble(_holeTo); Render(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            Hit h = HitAt(e.Location);
            if (h != null) Press(h.Id);
        }

        /// <summary>כמו לחיצה (גם מהמקלדת ומהבדיקות).</summary>
        internal void Press(string id)
        {
            if (Clicked != null) Clicked(id);
        }

        /// <summary>הכפתורים בבועה הנוכחית (לבדיקות): המזהה והמלבן בקואורדינטות של החלון.</summary>
        internal List<KeyValuePair<string, RectangleF>> Buttons()
        {
            List<KeyValuePair<string, RectangleF>> r = new List<KeyValuePair<string, RectangleF>>();
            foreach (Hit h in _hits)
            {
                RectangleF x = h.R;
                x.Offset(_bubRect.X, _bubRect.Y);
                r.Add(new KeyValuePair<string, RectangleF>(h.Id, x));
            }
            return r;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
                if (_frame != null) { _frame.Dispose(); _frame = null; }
                if (_bub != null) { _bub.Dispose(); _bub = null; }
                if (_bubOld != null) { _bubOld.Dispose(); _bubOld = null; }
                if (_halo != null) { _halo.Dispose(); _halo = null; }
            }
            base.Dispose(disposing);
        }
    }
}
