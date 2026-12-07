using System;
using System.IO;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SubtitleStudioSetup
{
    /// <summary>**התקנה לכל המשתמשים** (0.9, לבקשת פרויקט ה-ISO): ``Subtext-Setup.exe /S /desktop /allusers``, בהרשאות מנהל.
    ///
    /// **ההתקנה עצמה נשארת למשתמש.** המתקין רק מעתיק את עצמו ל-``Program Files\Subtext\Setup`` ונרשם ב-Active Setup (‏HKLM).
    /// בכניסה הבאה של כל משתמש - גם משתמש שייווצר אחר כך - ווינדוס מריץ אצלו ``/S [/desktop] /activesetup``, וזו ההתקנה
    /// הרגילה ל-LOCALAPPDATA ול-HKCU. כך העדכון הקטן, ``Install.Refresh``, ״פתיחה באמצעות״ וההסרה עובדים בדיוק כמו היום,
    /// ואף עדכון לא כותב ל-Program Files ולא מבקש הרשאות מנהל.
    ///
    /// **לא מתקינים מיד למשתמש שמריץ.** בבניית ISO זה המשתמש הזמני של מצב הביקורת, ו-CopyProfile היה מעתיק את ההתקנה שלו
    /// (ואת הסימן ש-Active Setup כבר רץ אצלו) לכל משתמש חדש. גם הוא מקבל את התוכנה בכניסה הבאה, כמו כולם.
    ///
    /// ``/uninstall /allusers`` מוחק את הרישום ב-HKLM ואת התיקייה המשותפת. ההתקנות של המשתמשים נשארות: כל אחד מסיר את
    /// שלו, כמו היום.</summary>
    internal static class AllUsers
    {
        public const string Key = "SOFTWARE\\Microsoft\\Active Setup\\Installed Components\\Subtext";

        /// <summary>**לא להעלות בעדכון רגיל.** ווינדוס מריץ את StubPath שוב אצל כל משתמש שהגרסה אצלו (HKCU) נמוכה מזו -
        /// כלומר להעלות אותה = להריץ שוב את המתקין המשותף, הישן, אצל כולם. הרצה חוזרת של ``/allusers`` כותבת אותו מספר.</summary>
        public const string StubVersion = "1,0,0,0";

        public const string SetupName = "Subtext-Setup.exe";

        public static string SharedDir
        {
            get
            {
                // תהליך של 32 ביט היה מקבל כאן את Program Files (x86). המתקין הוא anycpu, אבל לא סומכים על זה
                string pf = Environment.GetEnvironmentVariable("ProgramW6432");
                if (string.IsNullOrEmpty(pf)) pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                return Path.Combine(Path.Combine(pf, "Subtext"), "Setup");
            }
        }

        /// <summary>מה ווינדוס מריץ אצל כל משתמש בכניסה. **בלי /allusers** - אחרת כל כניסה הייתה מנסה להירשם שוב.</summary>
        public static string StubPath(string sharedExe, bool desktop)
        {
            return "\"" + sharedExe + "\" /S" + (desktop ? " /desktop" : "") + " /activesetup";
        }

        public static int Install(Options o)
        {
            if (!IsAdmin()) { Log.W("allusers: needs an elevated run (administrator) - nothing changed"); return Codes.Error; }
            if (!string.IsNullOrEmpty(o.Dir)) Log.W("allusers: /D ignored - each user gets the usual per-user folder");

            string shared = Path.Combine(SharedDir, SetupName);
            string err;
            if (!PlaceShared(Application.ExecutablePath, shared, out err))
            {
                Log.W("allusers: copy to " + shared + " failed: " + err);
                return Codes.Error;
            }
            try
            {
                using (RegistryKey hklm = Machine()) Register(hklm, Key, StubPath(shared, o.Desktop));
            }
            catch (Exception ex)
            {
                Log.W("allusers: Active Setup key failed: " + ex.Message);
                return Codes.Error;
            }
            Log.W("allusers ok: " + shared + ", Active Setup " + StubVersion + (o.Desktop ? ", desktop shortcut" : ", no desktop shortcut"));
            return Codes.Ok;
        }

        public static int Remove()
        {
            if (!IsAdmin()) { Log.W("allusers uninstall: needs an elevated run (administrator) - nothing changed"); return Codes.Error; }
            try
            {
                using (RegistryKey hklm = Machine()) Unregister(hklm, Key);
            }
            catch (Exception ex)
            {
                Log.W("allusers uninstall: Active Setup key: " + ex.Message);
                return Codes.Error;
            }
            bool later = RemoveShared(SharedDir, Application.ExecutablePath);
            Log.W("allusers uninstall ok" + (later ? " - the running copy goes at the next restart" : ""));
            return Codes.Ok;
        }

        /// <summary>האם למשתמש הזה כבר יש Subtext מותקן (גרסה כלשהי). ריצה של Active Setup לא נוגעת בו: הוא מתעדכן לבד,
        /// והקיצורים שלו הם מה שהוא בחר. בלי זה, מנהל שמריץ ``/allusers`` עם מתקין ישן היה מחזיר משתמש קיים לגרסה ישנה,
        /// ומוסיף לו קיצור בשולחן העבודה שאולי מחק.</summary>
        internal static string Existing()
        {
            return Existing(Remover.RegisteredDir());
        }

        internal static string Existing(string registered)
        {
            if (string.IsNullOrEmpty(registered)) return null;
            try { return File.Exists(Path.Combine(registered, Prod.ExeName)) ? registered : null; }
            catch { return null; }
        }

        internal static bool IsAdmin()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        /// <summary>Active Setup של 64 ביט. ווינדוס קורא גם את Wow6432Node, אבל לא צריך שני מקומות.</summary>
        internal static RegistryKey Machine()
        {
            return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,
                Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32);
        }

        /// <summary>‏root ו-key הם פרמטרים כדי שהבדיקה תכתוב לענף משלה ב-HKCU, בלי הרשאות ובלי לגעת ב-HKLM.</summary>
        internal static void Register(RegistryKey root, string key, string stub)
        {
            using (RegistryKey k = root.CreateSubKey(key))
            {
                k.SetValue("", Prod.Name);
                k.SetValue("StubPath", stub);
                k.SetValue("Version", StubVersion);
                k.SetValue("IsInstalled", 1, RegistryValueKind.DWord);
            }
        }

        internal static void Unregister(RegistryKey root, string key)
        {
            root.DeleteSubKeyTree(key, false);
        }

        /// <summary>מעתיק את המתקין לתיקייה המשותפת דרך קובץ זמני, כדי שהעתקה שנקטעה לא תשאיר שם קובץ חצוי
        /// ש-StubPath מצביע עליו.</summary>
        internal static bool PlaceShared(string src, string dest, out string err)
        {
            err = null;
            if (Same(src, dest)) return true;                  // הורץ מהעותק המשותף עצמו
            string tmp = dest + ".new";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(src, tmp, true);
            }
            catch (Exception ex) { err = ex.Message; TryDel(tmp); return false; }

            // משתמש שנכנס ממש עכשיו מריץ את העותק הקודם - מחכים לו עד ~10 שניות
            for (int i = 0; i < 20; i++)
            {
                try
                {
                    if (File.Exists(dest)) File.Delete(dest);
                    File.Move(tmp, dest);
                    return true;
                }
                catch (Exception ex) { err = ex.Message; System.Threading.Thread.Sleep(500); }
            }
            TryDel(tmp);
            return false;
        }

        /// <summary>מוחק את המתקין המשותף ואת התיקיות שלו, **רק אם לא נשאר בהן שום דבר אחר** (מי שהתקין ידנית
        /// ל-``Program Files\Subtext`` שומר את שלו). אם זה העותק שרץ עכשיו, או שמשתמש מריץ אותו ברגע זה - הוא והתיקיות
        /// נמחקים באתחול הבא. מחזיר true כשמשהו נדחה לאתחול.</summary>
        internal static bool RemoveShared(string dir, string self)
        {
            string exe = Path.Combine(dir, SetupName);
            TryDel(exe + ".new");

            bool later = false;
            if (File.Exists(exe))
            {
                if (!Same(exe, self))
                    for (int i = 0; i < 20 && File.Exists(exe); i++)
                    {
                        try { File.Delete(exe); }
                        catch { System.Threading.Thread.Sleep(500); }
                    }
                if (File.Exists(exe)) later = NativeBits.DeleteOnReboot(exe);
            }

            bool dirGoes = !Directory.Exists(dir);
            if (!dirGoes && OnlyHas(dir, File.Exists(exe) ? exe : null))
            {
                if (File.Exists(exe)) dirGoes = NativeBits.DeleteOnReboot(dir);
                else
                    try { Directory.Delete(dir); dirGoes = true; }
                    catch (Exception ex) { Log.W("allusers rmdir " + dir + ": " + ex.Message); }
            }

            string parent = Path.GetDirectoryName(dir);
            if (dirGoes && Directory.Exists(parent) && OnlyHas(parent, Directory.Exists(dir) ? dir : null))
            {
                if (Directory.Exists(dir)) NativeBits.DeleteOnReboot(parent);    // אחרי התיקייה שבתוכה, באותו אתחול
                else
                    try { Directory.Delete(parent); }
                    catch (Exception ex) { Log.W("allusers rmdir " + parent + ": " + ex.Message); }
            }
            return later;
        }

        /// <summary>האם בתיקייה אין שום דבר חוץ מ-allowed (שיכול להיות null: תיקייה ריקה).</summary>
        private static bool OnlyHas(string dir, string allowed)
        {
            try
            {
                foreach (string e in Directory.GetFileSystemEntries(dir))
                    if (!Same(e, allowed)) return false;
                return true;
            }
            catch { return false; }
        }

        private static bool Same(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try
            {
                return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'),
                                     StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private static void TryDel(string p)
        {
            try { if (File.Exists(p)) File.Delete(p); }
            catch { }
        }
    }
}
