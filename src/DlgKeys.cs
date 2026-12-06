using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace SubtitleStudio
{
    /// <summary>**מפתחות לגיבוי** (0.9) - לגוגל או ל-Groq. בנימין: ״נגמר השימוש בזה, עובר לשימוש בזה. אפשר אפילו באותה הודעה עצמה״.
    /// מפתח בכל שורה; כשהמכסה של המפתח שבשימוש נגמרת (או שהשירות דוחה אותו), הבקשה ממשיכה במפתח הבא (`Ai.MoveOn`,
    /// `OpenAiStt.NextKey`). נפתח מכפתור קטן בחלון של המפתח הראשי - מי שלא צריך לא רואה אותו. **סגור לעוזר** (`AiWinCat`).</summary>
    internal class SpareKeysDlg : Dlg
    {
        private readonly bool _groq;
        private readonly Field _list;
        private readonly Lbl _status;
        private readonly Btn _test;
        private bool _busy;

        /// <summary>הטקסט של הכפתור שפותח את החלון - עם כמה מפתחות יש.</summary>
        internal static string ButtonText(bool groq)
        {
            int n = groq ? Stt.GroqSpare.Count : Ai.Spare.Count;
            return n == 0 ? Lang.T("מפתחות לגיבוי (לא חובה)")
                          : Lang.F("מפתחות לגיבוי: {0}", Theme.Ltr(n.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        public SpareKeysDlg(bool groq) : base(Lang.T("מפתחות לגיבוי"), Ico.Key, 560)
        {
            _groq = groq;
            Subtitle = groq ? Lang.F("{0} · כשהמכסה של מפתח נגמרת, ממשיכים בבא", Theme.Ltr("Groq"))
                            : Lang.T("גוגל · כשהמכסה של מפתח נגמרת, ממשיכים בבא");

            Row(Hint(groq
                ? Lang.T("כשהמכסה של המפתח הראשי נגמרת, התוכנה עוברת לבד למפתח הבא - גם באמצע תמלול. כל מפתח - מחשבון Groq אחר: מפתחות מאותו חשבון חולקים את אותה מכסה.")
                : Lang.T("כשהמכסה של המפתח הראשי נגמרת, התוכנה עוברת לבד למפתח הבא - גם באמצע עבודה. כל מפתח - מחשבון גוגל אחר: מפתחות מאותו חשבון חולקים בדרך כלל את אותה מכסה.")), 56, 10);

            Section(Lang.T("מפתח בכל שורה"));
            _list = new Field(true);
            _list.Ltr = true;
            // בלי Placeholder: בתיבה של כמה שורות ווינדוס לא מציגה אותו (EM_SETCUEBANNER) - נבדק בצילום חי
            List<string> now = new List<string>();
            List<string> src = groq ? Stt.GroqSpare : Ai.Spare;
            lock (src) now.AddRange(src);
            _list.Box.Text = string.Join("\r\n", now.ToArray());
            Row(_list, 112, 8);

            _test = new Btn();
            _test.Text = Lang.T("בדיקת המפתחות");
            _test.Icon = Ico.Check;
            _test.Kind = BtnKind.Subtle;
            _test.Click += delegate { TestAll(); };
            Row(_test, 38, 6);

            _status = Hint("");
            Row(_status, 40, 4);

            Buttons(Lang.T("שמירה"), Ico.Save, Lang.T("ביטול"));
        }

        /// <summary>המפתחות שבתיבה: שורה, רווח או פסיק מפרידים; בלי ריקים, בלי כפולים ובלי הראשי.</summary>
        internal static List<string> Parse(string text, string main)
        {
            List<string> res = new List<string>();
            foreach (string part in (text ?? "").Split(new char[] { '\r', '\n', ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string k = part.Trim();
                if (k.Length > 0 && k != main && !res.Contains(k)) res.Add(k);
            }
            return res;
        }

        private static string Tail(string k) { return Theme.Ltr("…" + (k.Length > 4 ? k.Substring(k.Length - 4) : k)); }

        private void TestAll()
        {
            if (_busy) return;
            List<string> keys = Parse(_list.Text, _groq ? Stt.GroqKey : Ai.Key);
            if (keys.Count == 0) { Say(Lang.T("צריך להדביק קודם את המפתח."), Theme.Warn); return; }
            _busy = true;
            _test.Enabled = false;
            Say(Lang.T("בודק..."), Theme.TextDim);
            bool groq = _groq;
            Thread t = new Thread(delegate ()
            {
                List<string> bad = new List<string>();
                string firstErr = null;
                foreach (string k in keys)
                {
                    string err;
                    bool ok = groq ? Stt.Groq.CheckKey(k, out err) : Ai.CheckKey(k, out err);
                    if (!ok) { bad.Add(Tail(k)); if (firstErr == null) firstErr = err; }
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _busy = false;
                        _test.Enabled = true;
                        if (bad.Count == 0)
                            Say(keys.Count == 1 ? Lang.T("המפתח תקין.") : Lang.F("כל {0} המפתחות תקינים.", Theme.Ltr(keys.Count.ToString())), Theme.Good);
                        else
                            Say(Lang.F("לא עובד: {0}. {1}", string.Join(", ", bad.ToArray()), firstErr ?? ""), Theme.Bad);
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void Say(string s, Color c)
        {
            _status.Text = s;
            _status.Color = c;
            _status.Invalidate();
        }

        protected override bool OnOk()
        {
            if (_groq)
            {
                Stt.SetGroqSpare(Parse(_list.Text, Stt.GroqKey));
                Settings.GroqSpareTouched = true;
            }
            else
            {
                Ai.SetSpare(Parse(_list.Text, Ai.Key));
                Settings.AiSpareTouched = true;
            }
            Settings.SaveAll();
            int n = _groq ? Stt.GroqSpare.Count : Ai.Spare.Count;
            if (n > 0 && !Settings.KeyOnDisk(_groq ? "groqkeys" : "aikeys"))
                Ui.Error(this, Lang.T("המפתח לא נשמר"),
                    Lang.T("המפתח פעיל עד שתסגרו את התוכנה, אבל הוא לא נכתב לקובץ ההגדרות, ובהפעלה הבאה הוא לא יהיה.") +
                    Environment.NewLine + Settings.LastError);
            return true;
        }
    }
}
