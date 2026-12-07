# test-import.ps1 - טקסט לכתוביות (0.8.9), ומהירות הניגון. כל מקרה נולד ממדידה ב-text-sweep.ps1 על טקסטים
# אמיתיים ומקרי קצה: פסקה ענקית, שורה ריקה אחת, פסוקים ושעות ביום, SRT שהודבק, טקסט מ-PDF, Markdown.
# צפוי: 40 בדיקות.
$ErrorActionPreference = 'Stop'
$env:SUBSTUDIO_TEST = '1'
$root = Split-Path $PSScriptRoot -Parent
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $root 'dist\Subtext.exe')))
$SF = [Reflection.BindingFlags]'NonPublic,Public,Static'
function T($n) { $asm.GetType("SubtitleStudio.$n") }
$pass = 0; $fail = 0
function Check($n, $ok, $d) { if ($ok) { $script:pass++; Write-Host "  ok    $n   $d" } else { $script:fail++; Write-Host "  FAIL  $n   $d" -ForegroundColor Red } }

$fmt = T 'Formats'
$optT = $asm.GetType('SubtitleStudio.Formats+TextImportOptions')
$imp3 = $fmt.GetMethods($SF) | Where-Object { $_.Name -eq 'ImportPlainText' -and $_.GetParameters().Count -eq 3 } | Select-Object -First 1
function Imp([string]$text, [hashtable]$set) {
    $o = [Activator]::CreateInstance($optT)
    $o.Auto = $true
    if ($set) { foreach ($k in $set.Keys) { $o.$k = $set[$k] } }
    $a = New-Object object[] 3; $a[0] = $text; $a[1] = $o; $a[2] = $null
    $cues = @($imp3.Invoke($null, $a))
    return @{ Cues = $cues; Info = $a[2] }
}
function Lines($c) { return @(([string]$c.Text) -split "`n") }
function AllFit($cues) {
    foreach ($c in $cues) { $ls = Lines $c; if ($ls.Count -gt 2) { return $false }; foreach ($l in $ls) { if ($l.Length -gt 42) { return $false } } }
    return $true
}
function MaxCps($cues) {
    $m = 0
    foreach ($c in $cues) { $ch = (([string]$c.Text) -replace '\s', '').Length; $s = [Math]::Max(0.001, ($c.End - $c.Start) / 1000.0); if ($ch / $s -gt $m) { $m = $ch / $s } }
    return $m
}
$nl = "`n"

Write-Host 'חלוקה'
$ten = (1..10 | ForEach-Object { "שורה מספר $_ של כתוביות" })
$r = Imp (($ten[0..4] -join $nl) + $nl + $nl + ($ten[5..9] -join $nl))
Check 'עשר שורות עם שורה ריקה אחת באמצע - עשר כתוביות (עד 0.8.9: שתיים)' ($r.Cues.Count -eq 10) ("cues=" + $r.Cues.Count)

$para = 'בשיעור הקודם דיברנו על היסודות, והיום אנחנו ממשיכים צעד אחד קדימה. חשוב להבין שכל מה שנלמד כאן נשען על מה שכבר ראינו, ולכן כדאי לחזור על החומר לפני שממשיכים. מי שלא היה בשיעור הקודם יכול למצוא את ההקלטה באתר, ושם יש גם סיכום קצר של כל הנקודות החשובות.'
$r = Imp $para
Check 'פסקה ארוכה - כמה כתוביות, כל אחת עד שתי שורות של 42' ($r.Cues.Count -ge 4 -and (AllFit $r.Cues)) ("cues=" + $r.Cues.Count)
Check 'ואפשר לקרוא אותן (עד 15 תווים בשנייה)' ((MaxCps $r.Cues) -le 15.5) ("max=" + [int](MaxCps $r.Cues))
$ends = @($r.Cues | Where-Object { ([string]$_.Text).TrimEnd() -match '[.,?!]$' }).Count
Check 'החיתוכים בסוף משפט או בפסיק' ($ends -eq $r.Cues.Count) ("$ends of " + $r.Cues.Count)
Check 'לא נאבדה אף מילה' ((($r.Cues | ForEach-Object { ([string]$_.Text) -replace "`n", ' ' }) -join ' ') -eq $para) ''
Check 'פיצול מדווח בתצוגה המקדימה' ($r.Info.SplitUnits -ge 1) ("split=" + $r.Info.SplitUnits)
# **רשימה במסמך מול דו-שיח** (0.8.26): בכתוביות ״- ״ = דובר נוסף; אבל במסמך עם כותרת ״# ״ - זו רשימה, ולא נכנסת כ״דו-שיח״ מזויף
$rMd = Imp ("# הכותרת`n`n- נקודה ראשונה`n- נקודה שנייה`n`n1. שלב אחד`n2. שלב שני") @{}
$mdText = ($rMd.Cues | ForEach-Object { [string]$_.Text }) -join ' | '
$rDl = Imp ("- שלום, מה שלומך?`n- ברוך השם, ואתה?") @{}
$dlText = ($rDl.Cues | ForEach-Object { [string]$_.Text }) -join ' | '
Check 'מסמך: ״- ״ ו-״1. ״ של רשימה יורדים; בלי כותרת - ״- ״ של דו-שיח נשאר' (($mdText -notmatch '(^|\n| \| )- ' -and $mdText -notmatch '1\. ' -and $mdText -match 'נקודה ראשונה') -and ($dlText -match '^- שלום')) ($mdText + ' || ' + $dlText)Check 'פיצול מדווח בתצוגה המקדימה' ($r.Info.SplitUnits -ge 1) ("split=" + $r.Info.SplitUnits)

$r = Imp ("שלום לכולם" + $nl + "וברוכים הבאים" + $nl + $nl + "היום נלמד על כתוביות")
Check 'קטע של שתי שורות קצרות - כתובית אחת עם השבירה שהוקלדה' ($r.Cues.Count -eq 2 -and ([string]$r.Cues[0].Text) -eq ("שלום לכולם" + $nl + "וברוכים הבאים")) ([string]$r.Cues[0].Text -replace "`n", ' / ')

$r = Imp ("- שלום, מה שלומך?" + $nl + "- ברוך השם, ואתה?")
Check 'דיאלוג: ״- ״ בתחילת השורות נשאר' ($r.Cues.Count -eq 1 -and ([string]$r.Cues[0].Text).StartsWith('- ')) ([string]$r.Cues[0].Text -replace "`n", ' / ')

$r = Imp ("למה דווקא כאן?" + $nl + "כניסה אטרקטיבית לשוק עם אפשרויות רכישה במחירים טובים ביחס לפוטנציאל של האזור כולו, לאורך זמן.")
Check 'כותרת בתחילת פסקה - כתובית משלה' ([string]$r.Cues[0].Text -eq 'למה דווקא כאן?') ([string]$r.Cues[0].Text)

$wrapped = "זהו טקסט שהועתק ממסמך ונשבר לשורות באמצע המשפטים, כמו שקורה בדואר`nאלקטרוני ובמסמכים ישנים. התוכנה צריכה לחבר את השורות בחזרה למשפטים`nשלמים ורק אחר כך לחלק אותם לכתוביות."
$r = Imp $wrapped
$joined = ($r.Cues | ForEach-Object { ([string]$_.Text) -replace "`n", ' ' }) -join ' | '
Check 'פסקה שנשברה בעימוד - ״בדואר אלקטרוני״ באותה כתובית' ($joined -match 'בדואר אלקטרוני') $joined

$r = Imp 'הזדמנות ייחודית לפנטהאוזים — הזדמנות יוצאת דופן ליהנות מנכס יוקרתי בתנאי רכישה אטרקטיביים במיוחד לכל המשפחה'
$bad = @($r.Cues | Where-Object { ([string]$_.Text).StartsWith([string][char]0x2014) }).Count
Check 'מקף מפריד לא פותח כתובית' ($bad -eq 0) (($r.Cues | ForEach-Object { [string]$_.Text -replace "`n", ' / ' }) -join ' | ')

Write-Host 'זמנים בתחילת שורה'
$r = Imp ("0:00 פתיחה" + $nl + "0:45 למה צריך כתוביות" + $nl + "2:10 כתיבת הטקסט")
Check 'פרקים של יוטיוב: הזמנים משמשים' ($r.Info.StampsUsed -eq 3 -and $r.Cues[1].Start -eq 45000 -and ([string]$r.Cues[1].Text) -eq 'למה צריך כתוביות') ("start=" + $r.Cues[1].Start)
$r = Imp ("1:1 בראשית ברא אלהים את השמים ואת הארץ" + $nl + "1:2 והארץ היתה תהו ובהו וחשך על פני תהום" + $nl + "1:3 ויאמר אלהים יהי אור ויהי אור")
Check 'פסוקים ״1:1״ - לא חותמות (צפוף מכדי לקרוא), והמספר נשאר בטקסט' ($r.Info.StampsUsed -eq 0 -and ([string]$r.Cues[0].Text).StartsWith('1:1')) ("used=" + $r.Info.StampsUsed)
$clock = "7:15 יצאנו מהבית" + $nl + "10:30 הגענו לחניון" + $nl + "13:00 עצרנו לארוחת צהריים" + $nl + "16:45 התחלנו לחזור"
$r = Imp $clock @{ MediaMs = [long]180000 }
Check 'שעות ביום בסרטון של שלוש דקות - לא חותמות' ($r.Info.StampsUsed -eq 0) ("used=" + $r.Info.StampsUsed)
$r = Imp ("[00:00:01] שלום לכולם" + $nl + "[00:00:04] היום נלמד על כתוביות" + $nl + "[00:00:08] זה פשוט מאוד")
Check 'תמלול עם זמנים בסוגריים' ($r.Info.StampsUsed -eq 3 -and $r.Cues[2].Start -eq 8000) ("start=" + $r.Cues[2].Start)
$r = Imp ("0:05 " + $para + $nl + "0:20 וזה הסוף")
$inside = @($r.Cues | Where-Object { $_.End -le 20000 }).Count
Check 'יחידה ארוכה עם חותמת: הכתוביות שלה נכנסות עד החותמת הבאה' ($inside -eq $r.Cues.Count - 1) ("$inside of " + ($r.Cues.Count - 1))

Write-Host 'קובץ כתוביות שהודבק כטקסט'
$r = Imp ("00:00:01.000 --> 00:00:03.500" + $nl + "שלום לכולם" + $nl + $nl + "00:00:04.000-->00:00:06.000" + $nl + "וברוכים הבאים" + $nl + $nl + "00:00:07,000 -- > 00:00:09,000" + $nl + "היום נלמד")
Check 'SRT ״שבור״ - נטען עם הזמנים' ($r.Info.WasSubtitles -and $r.Cues.Count -eq 3 -and $r.Cues[0].Start -eq 1000 -and $r.Cues[2].End -eq 9000) ("cues=" + $r.Cues.Count)
$r = Imp ("1" + $nl + "00:00:01,000 --> 00:00:03,500" + $nl + "שלום" + $nl + $nl + "2" + $nl + "00:00:04,000 --> 00:00:06,000" + $nl + "להתראות")
$junk = @($r.Cues | Where-Object { ([string]$_.Text) -match '-->|^\d+$' }).Count
Check 'SRT רגיל: בלי מספרים וחיצים בכתוביות' ($r.Cues.Count -eq 2 -and $junk -eq 0) ("cues=" + $r.Cues.Count)
$r = Imp ("מאמר רגיל בלי זמנים" + $nl + "00:00:01,000 --> 00:00:02,000" + $nl + "שורה" + $nl + $nl + "ועוד פסקה ארוכה מאוד של טקסט רגיל שאין בה שום זמן" + $nl + "ועוד אחת" + $nl + "ועוד שורה")
Check 'שורת זמן מקרית בתוך מאמר - לא הופכת אותו לקובץ כתוביות' (-not $r.Info.WasSubtitles) ''

Write-Host 'ניקוי'
$pdf = "משקר" + [char]0x200F + "ויש" + [char]0x200F + "לו" + [char]0x200F + "כסף," + [char]0x200F + "או" + [char]0x200F + "ששמע" + [char]0x200F + "לשון" + [char]0x200F + "הרע"
$r = Imp $pdf
Check 'טקסט מ-PDF: תווי הכיוון במקום רווחים הופכים לרווחים' (([string]$r.Cues[0].Text -replace "`n", ' ') -eq 'משקר ויש לו כסף, או ששמע לשון הרע') ([string]$r.Cues[0].Text -replace "`n", ' / ')
$r = Imp ("שנת " + [char]0x200F + "2026 הייתה טובה")
Check 'תו כיוון בודד בטקסט רגיל - נעלם, בלי רווח מיותר' (([string]$r.Cues[0].Text) -eq 'שנת 2026 הייתה טובה') ([string]$r.Cues[0].Text)
$r = Imp ("# הכותרת" + $nl + $nl + "פסקה עם **הדגשה** באמצע")
$all = ($r.Cues | ForEach-Object { [string]$_.Text }) -join ' | '
Check 'Markdown: בלי ״#״ ובלי ״**״' ($all -notmatch '\*\*|#') $all
$r = Imp ("1. שלום לכולם" + $nl + "2. היום נלמד" + $nl + "3. זה פשוט")
Check 'מספור רץ 1. 2. 3. יורד' (([string]$r.Cues[0].Text) -eq 'שלום לכולם') ([string]$r.Cues[0].Text)
$r = Imp ("המסקנה:" + $nl + "1. לבדוק" + $nl + "ועוד דבר")
Check 'מספור חלקי נשאר - הוא חלק מהטקסט' (@($r.Cues | Where-Object { ([string]$_.Text) -eq '1. לבדוק' }).Count -eq 1) (($r.Cues | ForEach-Object { [string]$_.Text }) -join ' | ')

Write-Host 'קצוות'
$r = Imp "   `n`n `t `n"
Check 'טקסט ריק - אפס כתוביות, בלי חריגה' ($r.Cues.Count -eq 0) ''
$r = Imp 'https://www.example.com/some/very/long/path/that/goes/on/and/on/without/any/spaces/at/all/forever'
Check 'מילה ארוכה בלי רווחים - כתובית אחת, בלי לולאה ובלי חריגה' ($r.Cues.Count -eq 1) ''
$hour = (1..150 | ForEach-Object { $para }) -join ($nl + $nl)
$sw = [Diagnostics.Stopwatch]::StartNew(); $r = Imp $hour; $ms = $sw.ElapsedMilliseconds
Check 'שיעור של שעה (150 פסקאות) - קריא כולו, ומהר (התצוגה המקדימה רצה בכל הקלדה)' ((AllFit $r.Cues) -and $ms -lt 1500) ("cues=" + $r.Cues.Count + " ms=$ms")

Write-Host 'מהירות הניגון'
$sp = T 'SpeedPicker'
$step = $sp.GetMethod('StepFrom', $SF); $snap = $sp.GetMethod('Snap', $SF)
function St($v, $d) { return [double]$step.Invoke($null, @([double]$v, [int]$d)) }
Check 'צעד: 0.25 עולה ל-0.3, ומ-1 ל-1.1 (עשיריות שלמות, ודרך 1)' ((St 0.25 1) -eq 0.3 -and (St 1 1) -eq 1.1 -and (St 1.25 1) -eq 1.3 -and (St 1.25 -1) -eq 1.2 -and (St 0.3 -1) -eq 0.25) ("" + (St 0.25 1) + " " + (St 1 1) + " " + (St 1.25 1) + " " + (St 1.25 -1))
Check 'גבולות: לא מתחת ל-0.25 ולא מעל 4; וקרוב לרגילה - רגילה' ((St 4 1) -eq 4 -and (St 0.25 -1) -eq 0.25 -and [double]$snap.Invoke($null, @([double]1.02)) -eq 1 -and [double]$snap.Invoke($null, @([double]9)) -eq 4) ''

Write-Host 'הקלדת ערך בפס הגרירה'
Add-Type -AssemblyName System.Windows.Forms
$slT = T 'Slider'
$IF = [Reflection.BindingFlags]'NonPublic,Public,Instance'
function Typed($text, [bool]$enter) {
    $f = New-Object Windows.Forms.Form; $f.ShowInTaskbar = $false; $f.StartPosition = 'Manual'; $f.Location = New-Object Drawing.Point -9000, 0
    $s = [Activator]::CreateInstance($slT); $s.Min = 5; $s.Max = 500; $s.Step = 5; $s.Value = 200; $s.Editable = $true; $s.TypeMin = 1; $s.TypeMax = 50000; $s.Suffix = ' MB'
    $s.Width = 400; $f.Controls.Add($s); $f.Show()
    $slT.GetMethod('BeginEdit', $IF).Invoke($s, @()) | Out-Null
    $box = $slT.GetField('_box', $IF).GetValue($s)
    $box.Text = $text
    $slT.GetMethod('Commit', $IF).Invoke($s, @([bool]$enter)) | Out-Null
    $v = $s.Value; $vis = $box.Visible
    $f.Close(); $f.Dispose()
    return @{ V = $v; Open = $vis }
}
$a = Typed '16' $true
Check 'מקלידים 16 - בדיוק 16 (בגרירה: צעדים של 5)' ($a.V -eq 16 -and -not $a.Open) ("v=" + $a.V)
$a = Typed '16,5 MB' $true
Check '״16,5 MB״ - מובן כ-16.5' ($a.V -eq 16.5) ("v=" + $a.V)
$a = Typed '99999' $true; $b = Typed '0' $true
Check 'מעבר לגבולות ההקלדה - לגבול (50,000 / 1)' ($a.V -eq 50000 -and $b.V -eq 1) ("high=" + $a.V + " low=" + $b.V)
$a = Typed 'שלום' $true; $b = Typed '30' $false
Check 'טקסט לא תקין, או Esc - הערך לא משתנה' ($a.V -eq 200 -and $b.V -eq 200) ("bad=" + $a.V + " esc=" + $b.V)

# **הטקסט המנחה בתיבה של כמה שורות** (7.12.2026): ווינדוס לא מציגה EM_SETCUEBANNER בתיבה כזאת, ו״הדביקו כאן את הטקסט...״ בחלון הזה לא נראה
# אף פעם - ניסיון ישן צויר מתחת לתיבה. כאן: חלון אמיתי מחוץ למסך (בלי לקחת מיקוד), PrintWindow, וסופרים ״דיו״ בתוך התיבה
Write-Host 'הטקסט המנחה'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class CueShotW {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
}
'@
$IF = [Reflection.BindingFlags]'NonPublic,Public,Instance'
function PumpCue($ms) { $e = [DateTime]::Now.AddMilliseconds($ms); while ([DateTime]::Now -lt $e) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 } }
# כמה פיקסלים בתיבה שונים מהרקע שלה, ואיפה מרכז הכובד שלהם (0 = שמאל, 1 = ימין)
function CueInk($form, $fld) {
    $form.Refresh(); PumpCue 250
    $bmp = New-Object Drawing.Bitmap $form.Width, $form.Height
    $g = [Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [void][CueShotW]::PrintWindow($form.Handle, $dc, 0); $g.ReleaseHdc($dc); $g.Dispose()
    $box = $fld.Box; $pt = $form.PointToClient($box.PointToScreen([Drawing.Point]::Empty))
    $bg = $box.BackColor; $n = 0; $sx = 0.0
    for ($y = $pt.Y; $y -lt $pt.Y + $box.Height; $y += 1) { for ($x = $pt.X; $x -lt $pt.X + $box.Width; $x += 1) {
        $c = $bmp.GetPixel($x, $y)
        if ([Math]::Abs($c.R - $bg.R) + [Math]::Abs($c.G - $bg.G) + [Math]::Abs($c.B - $bg.B) -gt 90) { $n++; $sx += ($x - $pt.X) / [double]$box.Width }
    } }
    $bmp.Dispose()
    return @{ N = $n; X = $(if ($n -gt 0) { $sx / $n } else { -1 }) }
}
function CueForm([bool]$ltr, [string]$cue) {
    $f = New-Object Windows.Forms.Form
    $f.FormBorderStyle = 'None'; $f.StartPosition = 'Manual'; $f.Location = New-Object Drawing.Point -4000, 0; $f.ShowInTaskbar = $false
    $f.ClientSize = New-Object Drawing.Size 420, 160; $f.RightToLeft = 'Yes'
    $fld = [Activator]::CreateInstance((T 'Field'), $IF -bor [Reflection.BindingFlags]::CreateInstance, $null, @($true), $null)
    $fld.SetBounds(10, 10, 400, 140); $f.Controls.Add($fld)
    if ($ltr) { $fld.Ltr = $true }
    $fld.Placeholder = $cue
    [void]$f.Handle
    [void][Windows.Forms.Control].GetMethod('CreateControl', $IF, $null, [Type[]]@([bool]), $null).Invoke($f, @($true))
    [void][CueShotW]::ShowWindow($f.Handle, 4); PumpCue 400
    return @{ F = $f; Fld = $fld }
}
$cf = CueForm $false 'הדביקו כאן את הטקסט. שורה ריקה בין קטעים = כתובית נפרדת.'
$withCue = CueInk $cf.F $cf.Fld
$cf.Fld.Placeholder = ''
$noCue = CueInk $cf.F $cf.Fld
Check 'תיבה של כמה שורות: הטקסט המנחה נראה באמת (ובלעדיו - התיבה ריקה)' ($withCue.N -gt 150 -and $noCue.N -lt 10) ("ink=" + $withCue.N + " without=" + $noCue.N)
# הצד - ברמז קצר (ארוך ממלא את כל הרוחב, ומרכז הכובד באמצע)
$cf.Fld.Placeholder = 'הדביקו כאן'
$short = CueInk $cf.F $cf.Fld
Check 'תיבה מימין לשמאל: הטקסט המנחה מימין' ($short.N -gt 30 -and $short.X -gt 0.7) ("x=" + [Math]::Round($short.X, 2))
$cf.Fld.Placeholder = 'הדביקו כאן את הטקסט. שורה ריקה בין קטעים = כתובית נפרדת.'
$cf.Fld.Box.Text = ' '
$typed = CueInk $cf.F $cf.Fld
$cf.Fld.Box.Text = ''
$back = CueInk $cf.F $cf.Fld
Check 'כותבים - הטקסט המנחה נעלם; מוחקים הכול - הוא חוזר' ($typed.N -lt 10 -and $back.N -gt 150) ("typed=" + $typed.N + " cleared=" + $back.N)
$cf.F.Close(); $cf.F.Dispose()
$cf = CueForm $true 'מדביקים כאן מפתח'
$ltrInk = CueInk $cf.F $cf.Fld
Check 'תיבה של מפתחות (משמאל לימין): הטקסט המנחה משמאל, איפה שהסמן יעמוד' ($ltrInk.N -gt 30 -and $ltrInk.X -lt 0.3) ("ink=" + $ltrInk.N + " x=" + [Math]::Round($ltrInk.X, 2))
$cf.F.Close(); $cf.F.Dispose()

Write-Host ""
# ציטוט בכיוון של עצמו (0.9, סבב הצילומים של 7.12.2026): בממשק האנגלי ״The first: “למה צריך כתוביות?”״ - סימן השאלה נראה בתחילת
# המשפט העברי. ‏Theme.OwnDir עוטף לפי האות הראשונה, והתצוגה המקדימה של החלון משתמשת בו - בשני הכיוונים
$own = (T 'Theme').GetMethod('OwnDir', $SF)
$rle = [string][char]0x202B; $lre = [string][char]0x202A; $pdf = [string][char]0x202C
$o1 = [string]$own.Invoke($null, @('למה צריך כתוביות?')); $o2 = [string]$own.Invoke($null, @('Why subtitles?')); $o3 = [string]$own.Invoke($null, @('12:30'))
Check 'ציטוט בכיוון של עצמו: עברית ב-RLE, לועזית ב-LRE, בלי אותיות - כמו שהוא' ($o1 -eq ($rle + 'למה צריך כתוביות?' + $pdf) -and $o2 -eq ($lre + 'Why subtitles?' + $pdf) -and $o3 -eq '12:30') ''
$INS = [Reflection.BindingFlags]'NonPublic,Public,Instance'
function PreviewIn([string]$lang, [string]$text) {
    [void](T 'Lang').GetMethod('Set', $SF).Invoke($null, @($lang))
    $d = [Activator]::CreateInstance((T 'ImportTextDlg'), $INS -bor [Reflection.BindingFlags]::CreateInstance, $null, @([int64]0, $true, [int64]600000), $null)
    $d.SetText($text)
    $p = [string]$d.GetType().GetField('_preview', $INS).GetValue($d).Text
    $d.Dispose()
    [void](T 'Lang').GetMethod('Set', $SF).Invoke($null, @('he'))
    return $p
}
$pEn = PreviewIn 'en' ("למה צריך כתוביות?`r`n" + 'יש אנשים שלא שומעים טוב, ויש מי שצופה בסרטון בלי קול.')
$pHe = PreviewIn 'he' ("Why do we need subtitles?`r`n" + 'Some people do not hear well, and some watch a video without sound.')
Check 'התצוגה המקדימה: ציטוט עברי בממשק האנגלי, ולועזי בממשק העברי - כל אחד בכיוון שלו' ($pEn.Contains($rle + 'למה צריך כתוביות?' + $pdf) -and $pHe.Contains($lre + 'Why do we need subtitles?' + $pdf)) (($pEn -replace "`r?`n", ' / ') + ' || ' + ($pHe -replace "`r?`n", ' / '))

Write-Host ("{0} passed, {1} failed" -f $pass, $fail)
if ($fail -gt 0) { exit 1 }
