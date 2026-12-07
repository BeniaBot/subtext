using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SubtitleStudio
{
    /// <summary>**הסיור המודרך (0.9).** בנימין (6.12): ״ההדרכה צריכה לעבוד ללא תלות במנועים חיצוניים״; ״שהתוכנה תציע את ההדרכה באופן
    /// אוטומטי בפתיחה הראשונה ותמיד אופציונלי עם ההגדרות״; ״בכניסה... בברירת מחדל בלי קול, אבל תופיע שם אפשרות להדליק״; ״שיקול דעת
    /// ממש חשוב, מה דברים ייכנסו להדרכה ואיזה לא״; ״בכל שלב... דילוג, יציאה מההדרכה, ולחזור אליה מתישהו״.
    ///
    /// **מה נכנס** (בנימין, 7.12: ״הסיור המודרך קצר מדי וחסר חלקים חשובים״): הדרך הבסיסית - לפתוח, לנגן, כתובית חדשה, לכתוב ולדייק,
    /// הרשימה, פס הקול; **מה שבתוך שני התפריטים** - תמלול ויבוא טקסט, תזמון, איות ותרגום, עיצוב, חיתוך וטשטוש, הקטנה/המרה/GIF - כל אחד
    /// עם התפריט עצמו פתוח (רק הקבוצה שלו, לתצוגה בלבד - `TourMenuShow`) והפריט העיקרי מודגש; שמירה, וידאו חדש, העוזר, ואיפה הסיור
    /// מחכה. **מה לא:** הגדרות, ערכת צבע, ביטול/חזרה, זום ומהירות.
    ///
    /// **ממסך הפתיחה** הסיור פותח קובץ לדוגמה שכולו בקוד (`TourDemo`), ובתחנות של הנגן ו״כתובית חדשה כאן״ אפשר לנסות עליו באמת;
    /// בסוף (או ביציאה) הוא נסגר בלי שאלה ובלי גיבוי. **כשקובץ של המשתמש פתוח** - אותן תחנות על מה שפתוח, ושום דבר לא ״חי״.</summary>
    internal partial class MainForm
    {
        private TourOverlay _tour;
        private List<TourStop> _tourStops;
        private int _tourAt;
        private bool _tourDemo, _tourFromHero, _tourExiting;
        private Timer _tourWatch, _tourOffer;
        private int _tourOfferTries;

        internal bool TourActive { get { return _tour != null; } }
        internal TourOverlay Tour { get { return _tour; } }
        internal int TourAt { get { return _tourAt; } }
        internal bool TourDemoOpen { get { return _tourDemo; } }
        internal List<TourStop> TourStopsNow { get { return _tourStops; } }

        private static List<TourStop> MakeTourStops(bool fromHero)
        {
            List<TourStop> r = new List<TourStop>();
            r.Add(new TourStop("welcome", Lang.T("סיור קצר בתוכנה"), null, false));
            if (fromHero)
                r.Add(new TourStop("hero", Lang.T("מתחילים כאן"),
                    Lang.T("גוררים לכאן וידאו או קובץ קול, או לוחצים ״עיון בקבצים״. בשביל הסיור נפתח קובץ לדוגמה."), false));
            else
                r.Add(new TourStop("open", Lang.T("פתיחה"),
                    Lang.T("כך פותחים וידאו, קובץ קול או קובץ כתוביות. אפשר גם פשוט לגרור קובץ לחלון."), false));
            r.Add(new TourStop("player", Lang.T("הנגן"),
                Lang.T("מקש הרווח מנגן ועוצר - נסו. אפשר גם להאט את ההשמעה כדי לדייק."), fromHero));
            r.Add(new TourStop("add", Lang.T("כתובית חדשה"),
                Lang.T("עוצרים איפה שהדיבור מתחיל ולוחצים כאן. הכתובית נוצרת בדיוק במקום של הנגן."), fromHero));
            r.Add(new TourStop("edit", Lang.T("כותבים ומדייקים"),
                Lang.T("כאן כותבים את הטקסט. ״מהנגן״ קובע את ההתחלה או את הסוף לפי המקום של הנגן."), false));
            r.Add(new TourStop("list", Lang.T("כל הכתוביות"),
                Lang.T("לחיצה על שורה מעבירה אליה את הנגן. בקליק ימני - איות, חלוקה ואיחוד."), false));
            r.Add(new TourStop("timeline", Lang.T("פס הקול"),
                Lang.T("רואים איפה מדברים. גוררים כתובית כדי להזיז אותה, ומושכים את הקצה כדי להאריך."), false));
            r.Add(new TourStop("auto", Lang.T("כתוביות בלי להקליד"),
                Lang.T("בתפריט ״כתוביות״: התמלול האוטומטי מקשיב וכותב לבד. יש לכם כבר את הטקסט? ״יצירת כתוביות מטקסט״ מחלקת ומתזמנת אותו."), false));
            r.Add(new TourStop("timing", Lang.T("תזמון"),
                Lang.T("הכתוביות מקדימות או מאחרות? ״הזזת תזמון״ מזיזה את כולן. ״תזמון אוטומטי לפי הדיבור״ מתאים אותן לקול - בלי אינטרנט."), false));
            r.Add(new TourStop("translate", Lang.T("איות ותרגום"),
                Lang.T("בדיקת איות, תרגום לשפה אחרת בלי לגעת בתזמונים, וחיפוש והחלפה בכל הכתוביות בבת אחת."), false));
            r.Add(new TourStop("style", Lang.T("איך הכתוביות נראות"),
                Lang.T("גופן, גודל, צבע, רקע ומיקום על המסך - ורואים מיד על התמונה איך זה ייראה בווידאו."), false));
            r.Add(new TourStop("save", Lang.T("שמירה"),
                Lang.T("שומר את הכתוביות לקובץ שכל נגן ואתר מכירים. כדי להמשיך אחר כך מאותה נקודה - ״שמירת הפרויקט״ בתפריט הכתוביות."), false));
            r.Add(new TourStop("cut", Lang.T("חיתוך וטשטוש"),
                Lang.T("בתפריט ״כלים״: חותכים קטעים מהקובץ, ומסתירים פנים, שלט או כיתוב - באזור ובזמן שבוחרים."), false));
            r.Add(new TourStop("share", Lang.T("לשתף ולהמיר"),
                Lang.T("קובץ קטן לוואטסאפ, סוג קובץ אחר - גם רק הקול מתוך וידאו - או GIF מהקטע המסומן. ועוד כלים ב״כלים נוספים״."), false));
            r.Add(new TourStop("export", Lang.T("וידאו חדש עם הכתוביות"),
                Lang.T("בסוף לוחצים כאן. נוצר קובץ חדש, והמקור לא משתנה."), false));
            r.Add(new TourStop("assistant", Lang.T("העוזר החכם"),
                Lang.T("כותבים או אומרים מה רוצים - ״תתרגם לאנגלית״, ״תמצא איפה מדברים על המחיר״ - והוא עושה. בפעם הראשונה הוא מסביר איך משיגים מפתח חינמי של גוגל."), false));
            r.Add(new TourStop("help", Lang.T("תמיד כאן"),
                Lang.T("הסיור, הקיצורים והסבר קצר - בכפתור הזה. בהצלחה!"), false));
            return r;
        }

        /// <summary>מתחיל את הסיור (מהעזרה, מההגדרות, או כהצעה בפתיחה הראשונה - <paramref name="offer"/>).</summary>
        internal void StartTour(bool offer)
        {
            if (_tour != null || IsDisposed) return;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            PausePlayer();
            _tourFromHero = _hero != null && _hero.Visible;
            _tourStops = MakeTourStops(_tourFromHero);
            _tourAt = 0;
            _tourExiting = false;
            if (offer) { Settings.TourOffered = true; Settings.SaveAll(); }
            _tour = new TourOverlay(this);
            _tour.VoiceOn = Settings.TourVoice && TourVoice.Available;
            _tour.Clicked += TourClicked;
            LocationChanged += TourFollow;
            ClientSizeChanged += TourFollow;     // אחרי ה-DoLayout של החלון (נרשם בבנאי, לפני)
            _tour.Begin();
            ShowTourStop();
            _tourWatch = new Timer();
            _tourWatch.Interval = 300;
            _tourWatch.Tick += delegate { TourWatch(); };
            _tourWatch.Start();
        }

        private void TourFollow(object sender, EventArgs e)
        {
            if (_tour == null) return;
            // התפריט הפתוח הולך עם הכפתור שלו; במזעור - נסגר, ובשחזור נפתח שוב
            if (WindowState == FormWindowState.Minimized) { TourMenuClose(); return; }
            PopupMenu pm = TourMenuNow;
            int bi; string[] groups; string mark;
            if (pm != null && TourMenuSpec(_tourStops[_tourAt].Id, out bi, out groups, out mark)) pm.PlaceForTour(_toolbarBtns[bi], RectangleToScreen(ClientRectangle));
            else if (!_tourExiting) TourMenuShow(_tourStops[_tourAt].Id);
            _tour.Follow();
            TourWatch();
        }

        /// <summary>כל שליש שנייה: אם מה שמסומן זז (פריסה מחדש, כתובית נוספה) - החור הולך איתו, בלי גלישה.</summary>
        private void TourWatch()
        {
            if (_tour == null || WindowState == FormWindowState.Minimized) return;
            // התפריט של התחנה נסגר במזעור - כאן הוא חוזר; ובכל פעימה הוא ממש מתחת לשכבה (`KeepBelow`): **אחרי שחזור ווינדוס השאיר
            // אותו מתחת לחלון הראשי** - ״גלוי״, במקום, ולא נראה (נמצא בהרצה אמיתית, 7.12)
            int bi; string[] groups; string mark;
            if (!_tourExiting && TourMenuSpec(_tourStops[_tourAt].Id, out bi, out groups, out mark))
            {
                PopupMenu pm = TourMenuNow;
                if (pm == null) TourMenuShow(_tourStops[_tourAt].Id); else _tour.KeepBelow(pm);
            }
            if (_tour.Busy) return;
            _tour.Snap(TourTarget(_tourExiting ? "help" : _tourStops[_tourAt].Id));
        }

        private bool TourCanResume { get { return Settings.TourStep >= 2 && Settings.TourStep < _tourStops.Count; } }

        private TourBubble TourBubbleFor(int i)
        {
            TourStop st = _tourStops[i];
            TourBubble b = new TourBubble();
            b.Title = st.Title;
            if (st.Id == "welcome")
            {
                b.Body = _tourFromHero
                    ? Lang.T("כשלוש דקות: איך פותחים קובץ, מוסיפים כתוביות ביד או אוטומטית, ויוצרים וידאו חדש.\nנעבוד על קובץ לדוגמה - שום דבר אצלכם לא ישתנה.\nאפשר לצאת בכל שלב.")
                    : Lang.T("כשלוש דקות: איך מוסיפים כתוביות ביד או אוטומטית, ויוצרים וידאו חדש.\nנעבור על המסך שפתוח עכשיו, בלי לשנות בו כלום.\nאפשר לצאת בכל שלב.");
                b.VoiceRow = TourVoice.Available;
                b.Hero = true;
                if (TourCanResume)
                {
                    b.Add("resume", Lang.T("להמשיך מאיפה שעצרתי"), "p");
                    b.Add("restart", Lang.T("להתחיל מההתחלה"), "s");
                    b.Add("later", Lang.T("לא עכשיו"), "l");
                }
                else
                {
                    b.Add("start", Lang.T("מתחילים"), "p");
                    b.Add("later", Lang.T("לא עכשיו"), "s");
                }
                return b;
            }
            b.Body = st.Body;
            b.Counter = Lang.F("{0} מתוך {1}", i, _tourStops.Count - 1);
            b.Step = i;
            b.Steps = _tourStops.Count - 1;
            b.VoiceIcon = TourVoice.Available;
            bool last = i == _tourStops.Count - 1;
            b.Add("next", last ? Lang.T("סיום") : Lang.T("הבא"), "p");
            if (i > 1) b.Add("prev", Lang.T("הקודם"), "s");
            if (!last) b.Add("exit", Lang.T("יציאה מהסיור"), "l");
            return b;
        }

        private TourBubble TourExitBubble(bool started)
        {
            TourBubble b = new TourBubble();
            b.Title = Lang.T("הסיור מחכה כאן");
            b.Body = started
                ? Lang.T("אפשר לחזור אליו בכל זמן - ולהמשיך מאותו מקום. גם מחלון ההגדרות.")
                : Lang.T("אפשר להתחיל אותו בכל זמן מהכפתור הזה, וגם מחלון ההגדרות.");
            b.VoiceIcon = TourVoice.Available;
            b.Add("done", Lang.T("הבנתי"), "p");
            return b;
        }

        private void ShowTourStop()
        {
            TourStop st = _tourStops[_tourAt];
            TourMenuShow(st.Id);
            TourBubble b = TourBubbleFor(_tourAt);
            _tour.Go(TourTarget(st.Id), b, st.Live && _tourDemo);
            TourSay(b);
        }

        // ---------- התפריט הפתוח בתחנה ----------

        private PopupMenu _tourMenu;

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);

        /// <summary>התפריט שהסיור פתח, **כשהוא באמת על המסך** (null = אין). לא `Visible` של WinForms: במזעור ווינדוס מסתיר את החלונות
        /// של החלון הראשי, ותפריט שנפתח ברגע השחזור נשאר מוסתר כשהדגל עדיין ״גלוי״ (נמצא בהרצה אמיתית, 7.12) - `TourWatch` פותח שוב.</summary>
        internal PopupMenu TourMenuNow { get { return _tourMenu != null && !_tourMenu.IsDisposed && _tourMenu.IsHandleCreated && IsWindowVisible(_tourMenu.Handle) ? _tourMenu : null; } }

        /// <summary>תחנה שמראה תפריט: איזה כפתור בסרגל (2 ״כתוביות״, 3 ״כלים״), אילו קבוצות ממנו, ואיזה פריט מודגש.</summary>
        private static bool TourMenuSpec(string id, out int button, out string[] groups, out string mark)
        {
            button = 2; groups = null; mark = null;
            switch (id)
            {
                case "auto": groups = new string[] { Lang.T("הבאת כתוביות") }; mark = Lang.T("תמלול אוטומטי"); break;
                case "timing": groups = new string[] { Lang.T("תזמון") }; mark = Lang.T("תזמון אוטומטי לפי הדיבור"); break;
                case "translate": groups = new string[] { Lang.T("טקסט ותרגום") }; mark = Lang.T("תרגום אוטומטי עם AI"); break;
                case "style": groups = new string[] { Lang.T("מראה") }; mark = Lang.T("עיצוב הכתוביות"); break;
                case "cut": button = 3; groups = new string[] { Lang.T("עריכה") }; mark = Lang.T("חיתוך קטעים"); break;
                case "share": button = 3; groups = new string[] { Lang.T("שיתוף והמרה"), Lang.T("עוד") }; mark = Lang.T("הקטנת הקובץ"); break;
                default: return false;
            }
            return true;
        }

        /// <summary>רק הקבוצות שביקשו מתוך התפריט המלא - הכותרת והפריטים שלה, עד הכותרת הבאה. **אותם פריטים** שהתפריט האמיתי בונה
        /// (`SubtitleMenuItems`/`VideoMenuItems`): השם, ההסבר והאייקון תמיד כמו בתוכנה.</summary>
        private static List<MenuItem> TourGroups(List<MenuItem> all, string[] groups)
        {
            List<MenuItem> r = new List<MenuItem>();
            foreach (string head in groups)
            {
                bool inside = false;
                foreach (MenuItem m in all)
                {
                    if (m.Header) inside = m.Text == head;
                    if (inside) r.Add(m);
                }
            }
            return r;
        }

        /// <summary>**התפריט האמיתי, פתוח מתחת לכפתור שלו, לתצוגה בלבד** (`PopupMenu` עם showOnly): בלי מיקוד ובלי לחיצות, והשכבה
        /// עולה מעליו (`TourOverlay.Raise`) - החור מראה אותו. תחנה אחרת, יציאה וסיום סוגרים אותו.</summary>
        private void TourMenuShow(string id)
        {
            TourMenuClose();
            int bi;
            string[] groups;
            string mark;
            if (!TourMenuSpec(id, out bi, out groups, out mark) || _toolbarBtns.Count <= bi) return;
            Btn anchor = _toolbarBtns[bi];
            if (!anchor.Visible || WindowState == FormWindowState.Minimized) return;
            List<MenuItem> items = TourGroups(bi == 2 ? SubtitleMenuItems() : VideoMenuItems(), groups);
            if (items.Count == 0) return;
            PopupMenu pm = new PopupMenu(items, 350, true);
            pm.Mark = pm.IndexOf(mark);
            pm.ShowForTour(anchor, RectangleToScreen(ClientRectangle));
            _tourMenu = pm;
            // הכפתור ״לחוץ״ כמו כשהתפריט שלו פתוח באמת - התפריט רחב ממנו, והטבעת תופסת גם את הכפתור שלידו
            _tourMenuBtn = anchor;
            anchor.Checked = true;
            if (_tour != null) _tour.Raise();
        }

        private Btn _tourMenuBtn;

        private void TourMenuClose()
        {
            if (_tourMenuBtn != null) { _tourMenuBtn.Checked = false; _tourMenuBtn = null; }
            if (_tourMenu == null) return;
            PopupMenu pm = _tourMenu;
            _tourMenu = null;
            try { pm.Close(); pm.Dispose(); }
            catch { }
        }

        private void TourSay(TourBubble b)
        {
            if (_tour != null && _tour.VoiceOn) TourVoice.Say(string.IsNullOrEmpty(b.Body) ? b.Title : b.Title + ". " + b.Body);
            else TourVoice.Stop();
        }

        /// <summary>לחיצה בבועה, או המקש שמקביל לה (`TourKey`).</summary>
        internal void TourClicked(string id)
        {
            if (_tour == null) return;
            switch (id)
            {
                case "start":
                case "restart": TourGo(1); break;
                case "resume": TourGo(Math.Max(1, Math.Min(_tourStops.Count - 1, Settings.TourStep))); break;
                case "later": TourExit(false); break;
                case "next":
                    if (_tourAt >= _tourStops.Count - 1) TourFinish();
                    else TourGo(_tourAt + 1);
                    break;
                case "prev": if (_tourAt > 1) TourGo(_tourAt - 1); break;
                case "exit": TourExit(true); break;
                case "done": EndTour(); break;
                case "voice": TourToggleVoice(); break;
            }
        }

        private void TourGo(int i)
        {
            if (i < 1 || i >= _tourStops.Count) return;
            // ממסך הפתיחה: מהתחנה השנייה והלאה - על קובץ הדוגמה; וחזרה לתחנה הראשונה - שוב מסך הפתיחה
            if (_tourFromHero)
            {
                if (i >= 2 && !_tourDemo) OpenTourDemo();
                else if (i < 2 && _tourDemo) CloseTourDemo();
            }
            _tourAt = i;
            ShowTourStop();
        }

        private void TourToggleVoice()
        {
            if (!TourVoice.Available) return;
            _tour.VoiceOn = !_tour.VoiceOn;
            Settings.TourVoice = _tour.VoiceOn;
            Settings.SaveAll();
            TourBubble b = _tourExiting ? TourExitBubble(Settings.TourStep >= 1) : TourBubbleFor(_tourAt);
            _tour.Refresh(b);
            TourSay(b);
        }

        /// <summary>״יציאה מהסיור״ / ״לא עכשיו״: זוכרים את התחנה (אם התחילו), סוגרים את קובץ הדוגמה, והזרקור עובר ל״?״ - משם חוזרים.</summary>
        private void TourExit(bool started)
        {
            if (started && _tourAt >= 1) { Settings.TourStep = _tourAt; Settings.SaveAll(); }
            TourMenuClose();
            CloseTourDemo();
            _tourExiting = true;
            TourBubble b = TourExitBubble(started || TourCanResume);
            _tour.Go(TourTarget("help"), b, false);
            TourSay(b);
        }

        private void TourFinish()
        {
            Settings.TourStep = 0;
            Settings.SaveAll();
            EndTour();
        }

        /// <summary>סוגר את השכבה (בדעיכה) ואת קובץ הדוגמה.</summary>
        internal void EndTour()
        {
            if (_tour == null) return;
            TourOverlay t = _tour;
            _tour = null;
            if (_tourWatch != null) { _tourWatch.Stop(); _tourWatch.Dispose(); _tourWatch = null; }
            LocationChanged -= TourFollow;
            ClientSizeChanged -= TourFollow;
            TourVoice.Stop();
            TourMenuClose();
            CloseTourDemo();
            t.FadeOut(null);
        }

        /// <summary>החלון נסגר באמצע הסיור: זוכרים את התחנה, והדוגמה נסגרת לפני ״לשמור?״.</summary>
        private void TourBeforeClose()
        {
            if (_tour == null) return;
            if (!_tourExiting && _tourAt >= 1) { Settings.TourStep = _tourAt; Settings.SaveAll(); }
            TourOverlay t = _tour;
            _tour = null;
            if (_tourWatch != null) { _tourWatch.Stop(); _tourWatch.Dispose(); _tourWatch = null; }
            LocationChanged -= TourFollow;
            ClientSizeChanged -= TourFollow;
            TourVoice.Stop();
            TourMenuClose();
            CloseTourDemo();
            try { t.Close(); t.Dispose(); }
            catch { }
        }

        /// <summary>המקשים בזמן הסיור: Enter = הכפתור הראשי, החץ בכיוון הקריאה = הבא, ההפוך = הקודם, Esc = יציאה. רווח ואותיות -
        /// לחלון (מנגן, כותב בתיבה). שאר הקיצורים (Ctrl+O, F5...) לא פועלים - הם פותחים חלונות על קובץ הדוגמה. Ctrl+N - כן, בדוגמה.</summary>
        private bool TourKey(Keys keyData)
        {
            if (_tour == null) return false;
            Keys key = keyData & Keys.KeyCode;
            bool mods = (keyData & (Keys.Control | Keys.Alt)) != 0;
            if (!mods)
            {
                if (key == Keys.Escape) { TourClicked(_tourExiting ? "done" : (_tourAt == 0 ? "later" : "exit")); return true; }
                if (key == Keys.Enter)
                {
                    if (_tourExiting) TourClicked("done");
                    else if (_tourAt == 0) TourClicked(TourCanResume ? "resume" : "start");
                    else TourClicked("next");
                    return true;
                }
                bool fwd = Lang.Rtl ? key == Keys.Left : key == Keys.Right;
                bool back = Lang.Rtl ? key == Keys.Right : key == Keys.Left;
                if ((fwd || back) && !InTextBox)
                {
                    if (!_tourExiting && _tourAt >= 1) TourClicked(fwd ? "next" : "prev");
                    return true;
                }
                if (key >= Keys.F1 && key <= Keys.F24) return true;
                return false;
            }
            if (keyData == (Keys.Control | Keys.N) && _tourDemo) return false;
            if ((keyData & Keys.Control) != 0 && (key == Keys.ControlKey || key == Keys.ShiftKey)) return false;
            return true;
        }

        // ---------- מה מסומן ----------

        private RectangleF TourCtl(Control c)
        {
            if (c == null || !c.Visible || c.Width <= 0 || c.Height <= 0) return RectangleF.Empty;
            Point p = PointToClient(c.PointToScreen(Point.Empty));
            return new RectangleF(p.X, p.Y, c.Width, c.Height);
        }

        private RectangleF TourHero(RectangleF r)
        {
            if (_hero == null || !_hero.Visible || r.IsEmpty) return RectangleF.Empty;
            Point p = PointToClient(_hero.PointToScreen(Point.Empty));
            r.Offset(p.X, p.Y);
            return r;
        }

        private static RectangleF TourUnion(RectangleF a, RectangleF b)
        {
            if (a.IsEmpty) return b;
            if (b.IsEmpty) return a;
            return RectangleF.Union(a, b);
        }

        /// <summary>המלבן של התחנה, בקואורדינטות של אזור הלקוח (ריק = בלי חור, הבועה באמצע).</summary>
        internal RectangleF TourTarget(string id)
        {
            RectangleF r = RectangleF.Empty;
            switch (id)
            {
                case "hero": return TourHero(_hero != null ? _hero.ZoneRect : RectangleF.Empty);
                case "open": return _toolbarBtns.Count > 0 ? TourCtl(_toolbarBtns[0]) : r;
                case "player":
                    r = TourCtl(_video);
                    r = TourUnion(r, TourCtl(_playBtn));
                    foreach (Btn b in _transportBtns) r = TourUnion(r, TourCtl(b));
                    r = TourUnion(r, TourCtl(_timeLbl));
                    r = TourUnion(r, TourCtl(_speedBtn));
                    r = TourUnion(r, TourCtl(_volBtn));
                    return r;
                case "add": return TourCtl(_addCueBtn);
                case "edit":
                    foreach (Control c in new Control[] { _text, _startF, _endF, _startLbl, _endLbl, _startHere, _endHere, _cpsLbl })
                        r = TourUnion(r, TourCtl(c));
                    foreach (Btn b in _editBtns) r = TourUnion(r, TourCtl(b));
                    return r;
                case "list": return TourCtl(_list);
                case "timeline":
                    r = TourCtl(_tl);
                    foreach (Btn b in _tlBtns) r = TourUnion(r, TourCtl(b));
                    return r;
                case "auto":
                case "timing":
                case "translate":
                case "style":
                case "cut":
                case "share":
                {
                    // הכפתור והתפריט שנפתח ממנו - רואים מאיפה הוא בא
                    int bi; string[] groups; string mark;
                    TourMenuSpec(id, out bi, out groups, out mark);
                    if (_toolbarBtns.Count > bi) r = TourCtl(_toolbarBtns[bi]);
                    PopupMenu pm = TourMenuNow;
                    if (pm != null) r = TourUnion(r, RectangleToClient(pm.Bounds));
                    return r;
                }
                case "save": return _toolbarBtns.Count > 1 ? TourCtl(_toolbarBtns[1]) : r;
                case "export": return TourCtl(_exportBtn);
                case "assistant": return TourCtl(_aiBtn);
                case "help":
                    if (_hero != null && _hero.Visible) return TourHero(_hero.LinkRect(0));
                    return TourCtl(_moreBtn);
            }
            return r;
        }

        // ---------- קובץ הדוגמה ----------

        /// <summary>פותח את קובץ הדוגמה (`TourDemo`) כמו קובץ אמיתי - בלי ffmpeg, בלי ״נפתחו לאחרונה״, ובלי גיבוי (`AutoSave`).</summary>
        private void OpenTourDemo()
        {
            if (_tourDemo) return;
            _engine.Close();
            if (_wave != null) _wave.Abort();
            _mi = TourDemo.Info();
            _mediaPath = TourDemo.Name;
            _contentContext = "";
            _engine.Open(_mediaPath, TourDemo.Silent());
            _video.HasMedia = true;
            _video.AudioOnly = false;
            _video.AspectW = _mi.Width;
            _video.AspectH = _mi.Height;
            _video.SetFrame(TourDemo.Picture(960, 540));
            _tl.DurationMs = _mi.DurationMs;
            _tl.InPoint = -1;
            _tl.OutPoint = -1;
            _tl.ZoomToFit();
            _cuts = null;
            _tl.Cuts = null;
            _wave = TourDemo.Wave();
            _tl.Wave = _wave;
            Formats.VideoFps = _mi.Fps;
            foreach (Btn b in _needMedia) { b.Enabled = true; b.Invalidate(); }
            _doc.Cues.Clear();
            foreach (Cue c in TourDemo.Cues()) _doc.Cues.Add(c);
            _doc.FilePath = null;
            _doc.Dirty = false;
            _doc.ClearHistory();
            _tourDemo = true;
            SyncAfterDocChange();
            // כתובית באמצע נבחרת, והנגן בתוכה - העורך מלא, והכתובית על התמונה
            if (_doc.Cues.Count > 4)
            {
                Cue sel = _doc.Cues[4];
                _doc.SelectNone();
                sel.Selected = true;
                LoadEditor();
                Seek((sel.Start + sel.End) / 2);
            }
            _list.Invalidate();
            _tl.Invalidate();
            DoLayout();
        }

        private void CloseTourDemo()
        {
            if (!_tourDemo) return;
            _tourDemo = false;
            PausePlayer();
            CloseEverything();
            ClearAutoSave();
            UpdateSteps();
            DoLayout();
        }

        // ---------- ההצעה בפתיחה הראשונה ----------

        /// <summary>**פעם אחת** (`Settings.TourOffered`): כשמסך הפתיחה גלוי, החלון פעיל ואין חלון אחר פתוח (עדכון, שחזור) - עד דקה וחצי.
        /// נפתח קובץ לפני כן - מציעים בפעם הבאה. בבדיקות - לא.</summary>
        private void ScheduleTourOffer()
        {
            if (Settings.TourOffered || Environment.GetEnvironmentVariable("SUBSTUDIO_TEST") == "1") return;
            _tourOfferTries = 0;
            _tourOffer = new Timer();
            _tourOffer.Interval = 2500;
            _tourOffer.Tick += delegate
            {
                _tourOfferTries++;
                if (_tour != null || Settings.TourOffered || _tourOfferTries > 36 || _hero == null || !_hero.Visible) { StopTourOffer(); return; }
                if (BusyWithWindow() || Form.ActiveForm != this || WindowState == FormWindowState.Minimized) return;
                StopTourOffer();
                StartTour(true);
            };
            _tourOffer.Start();
        }

        private void StopTourOffer()
        {
            if (_tourOffer == null) return;
            _tourOffer.Stop();
            _tourOffer.Dispose();
            _tourOffer = null;
        }
    }
}
