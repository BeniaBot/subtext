# test-tour.ps1 - הסיור המודרך (0.9): כל תחנה, בשלושה גדלים, מחוץ למסך.
#
# **מה נבדק:**
#   - לכל תחנה יש מה לסמן, בתוך החלון; הבועה בתוך החלון ולא מכסה את המסומן; הכפתורים בתוכה ולא זה על זה;
#     שום טקסט לא נחתך ב״...״ ושום עברית לא צוירה משמאל לימין (Theme.ClipLog / BidiLog).
#   - קובץ הדוגמה: נפתח בלי ffmpeg, לא נכנס ל״נפתחו לאחרונה״, לא נשמר בגיבוי, ונסגר בלי ״לשמור?״ - ומסך הפתיחה חוזר.
#   - הקודם / הבא / יציאה / המשך מאותה תחנה / סיום / סגירת החלון באמצע; המקשים; ההצעה בפתיחה הראשונה (פעם אחת).
#   - כשקובץ של המשתמש פתוח: אותן תחנות, בלי קובץ הדוגמה ובלי לשנות לו כלום.
#   - כל תחנה לתמונה (החלון + השכבה): %TEMP%\ss-shots\tour-<שפה>-<רוחב>-<מספר>-<תחנה>.png - לעין.
#
# הכול על קובץ הגדרות זמני (Settings.FileOverride) - ההגדרות של המשתמש לא נגעות.
#   test-tour.ps1 [-Lang en] [-Scale 1.5]
param([string]$Lang = 'he', [double]$Scale = 0, [switch]$Light)
$ErrorActionPreference = 'Stop'
$env:SUBSTUDIO_TEST = '1'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System.Runtime.InteropServices;
public static class TourDpi { [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern System.IntPtr GetWindow(System.IntPtr h, uint cmd); }
'@
[void][TourDpi]::SetProcessDPIAware()
[System.Windows.Forms.Application]::EnableVisualStyles()

$root = Split-Path $PSScriptRoot -Parent
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $root 'dist\Subtext.exe')))
$ST = [Reflection.BindingFlags]'NonPublic,Public,Static'
$IN = [Reflection.BindingFlags]'NonPublic,Public,Instance'
function TY($n) { return $asm.GetType("SubtitleStudio.$n") }

if ($Scale -le 0) { $g0 = [Drawing.Graphics]::FromHwnd([IntPtr]::Zero); $Scale = [Math]::Round($g0.DpiX / 96.0, 2); $g0.Dispose() }
(TY 'Theme').GetField('Scale', $ST).SetValue($null, [float]$Scale)
[void](TY 'Lang').GetMethod('Set', $ST).Invoke($null, @([string]$Lang))

$pass = 0; $fail = 0
function Check($n, $ok, $d) { if ($ok) { $script:pass++; Write-Host "  ok    $n   $d" } else { $script:fail++; Write-Host "  FAIL  $n   $d" -ForegroundColor Red } }

$S = TY 'Settings'
$work = Join-Path $env:TEMP ('ss-tour-' + [guid]::NewGuid().ToString('N').Substring(0, 6))
New-Item -ItemType Directory $work | Out-Null
$ini = Join-Path $work 'settings.ini'
$S.GetField('FileOverride', $ST).SetValue($null, [string]$ini)
$realIni = Join-Path $env:APPDATA 'SubtitleStudio\settings.ini'
$realHash = if (Test-Path $realIni) { (Get-FileHash $realIni).Hash } else { '' }
function SetS($n, $v) { $S.GetField($n, $ST).SetValue($null, $v) }
# הערכה הבהירה (-Light): התמונות בשם tour-<שפה>-light-...
(TY 'Theme').GetField('Dark', $ST).SetValue($null, (-not $Light))
$look = $(if ($Light) { "$Lang-light" } else { $Lang })
function GetS($n) { return $S.GetField($n, $ST).GetValue($null) }
function DiskVal($name) { if (-not (Test-Path $ini)) { return '' }; $l = Get-Content $ini -Encoding UTF8 | Where-Object { $_ -like "$name=*" }; if ($l) { return ([string]$l).Substring($name.Length + 1) } else { return '' } }
SetS 'TourOffered' $false; SetS 'TourStep' 0; SetS 'TourVoice' $false
$recent = $S.GetField('Recent', $ST).GetValue($null)
$recent.Clear(); $recent.Add('C:\nowhere\lecture.mp4')

$shots = Join-Path $env:TEMP 'ss-shots'
New-Item -ItemType Directory -Force $shots | Out-Null
Get-ChildItem $shots -Filter ("tour-$look-*.png") -ErrorAction SilentlyContinue | Remove-Item -Force

function Pump([int]$ms) { $sw = [Diagnostics.Stopwatch]::StartNew(); do { [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } while ($sw.ElapsedMilliseconds -lt $ms) }
function F($m, $n) { return $m.GetType().GetField($n, $IN).GetValue($m) }
function P($m, $n) { return $m.GetType().GetProperty($n, $IN).GetValue($m, $null) }
function Call($m, $n, $argv) { return $m.GetType().GetMethod($n, $IN).Invoke($m, $argv) }
function Press($m, $id) { Call $m 'TourClicked' @([string]$id) | Out-Null; Pump 30 }
function Key($m, $k) { return [bool](Call $m 'TourKey' @([System.Windows.Forms.Keys]$k)) }
function Ids($m) { $t = P $m 'Tour'; if ($null -eq $t) { return '' }; return (@((Call $t 'Buttons' @()) | ForEach-Object { $_.Key }) -join ',') }

function NewMain([int]$w, [int]$h) {
    $m = [Activator]::CreateInstance((TY 'MainForm'))
    $m.StartPosition = [System.Windows.Forms.FormStartPosition]::Manual
    $m.Location = New-Object Drawing.Point -3000, -3000
    $m.ClientSize = New-Object Drawing.Size $w, $h
    $m.Show()
    Pump 60
    $m.ClientSize = New-Object Drawing.Size $w, $h
    Pump 60
    return $m
}
function CloseMain($m) { try { $m.Close() } catch { }; try { $m.Dispose() } catch { }; Pump 30 }

# הבועה והשכבה מעל צילום של החלון - כמו שהמשתמש רואה
function Shot($m, $file) {
    $t = P $m 'Tour'
    $cs = $m.ClientSize
    # DrawToBitmap מצייר את כל החלון, עם שורת הכותרת והמסגרת - חותכים את אזור הלקוח, שעליו יושבת השכבה
    $full = New-Object Drawing.Bitmap $m.Width, $m.Height
    # החלון עצמו בלי היומנים: ברשימה ובציר כתובית ארוכה נחתכת ב״...״ בכוונה (main-shot.ps1) - כאן נבדקת הבועה
    $c0 = $themeT.GetField('ClipLog', $ST).GetValue($null); $b0 = $themeT.GetField('BidiLog', $ST).GetValue($null)
    Logs-Off
    $m.DrawToBitmap($full, (New-Object Drawing.Rectangle 0, 0, $m.Width, $m.Height))
    $bx = [int][Math]::Floor(($m.Width - $cs.Width) / 2); $by = [Math]::Max(0, $m.Height - $cs.Height - $bx)
    $bmp = New-Object Drawing.Bitmap $cs.Width, $cs.Height
    $g0 = [Drawing.Graphics]::FromImage($bmp)
    $g0.DrawImage($full, (New-Object Drawing.Rectangle 0, 0, $cs.Width, $cs.Height), (New-Object Drawing.Rectangle $bx, $by, $cs.Width, $cs.Height), [Drawing.GraphicsUnit]::Pixel)
    # התפריט שהסיור פתח - חלון משלו, מעל החלון ומתחת לשכבה
    $pm = P $m 'TourMenuNow'
    if ($pm) {
        $mb = New-Object Drawing.Bitmap $pm.Width, $pm.Height
        $pm.DrawToBitmap($mb, (New-Object Drawing.Rectangle 0, 0, $pm.Width, $pm.Height))
        $ml = $m.RectangleToClient($pm.Bounds)
        $g0.DrawImage($mb, $ml.X, $ml.Y, $mb.Width, $mb.Height); $mb.Dispose()
    }
    $g0.Dispose(); $full.Dispose()
    $themeT.GetField('ClipLog', $ST).SetValue($null, $c0); $themeT.GetField('BidiLog', $ST).SetValue($null, $b0)
    if ($t -and (P $t 'LastFrame')) { $lf = P $t 'LastFrame'; $g = [Drawing.Graphics]::FromImage($bmp); $g.DrawImage($lf, 0, 0, $lf.Width, $lf.Height); $g.Dispose() }
    $bmp.Save($file, [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}

$themeT = TY 'Theme'
function Logs-On { $script:clip = New-Object 'System.Collections.Generic.List[string]'; $script:bidi = New-Object 'System.Collections.Generic.List[string]'
    $themeT.GetField('ClipLog', $ST).SetValue($null, $script:clip); $themeT.GetField('BidiLog', $ST).SetValue($null, $script:bidi) }
function Logs-Off { $themeT.GetField('ClipLog', $ST).SetValue($null, $null); $themeT.GetField('BidiLog', $ST).SetValue($null, $null) }

$menuStops = @('auto', 'timing', 'translate', 'style', 'cut', 'share')
$N = 17       # פתיחה + 16 תחנות
# האם $top מעל $low בסדר החלונות (GW_HWNDPREV עד שמגיעים אליו)
function Above($top, $low) { $hw = $low; for ($k = 0; $k -lt 2000; $k++) { $hw = [TourDpi]::GetWindow($hw, 3); if ($hw -eq [IntPtr]::Zero) { return $false }; if ($hw -eq $top) { return $true } }; return $false }
function MenuOpen($m) { return ($null -ne (P $m 'TourMenuNow')) }
function RectIn($r, $w, $h, $slack) { return ($r.Left -ge -$slack -and $r.Top -ge -$slack -and $r.Right -le $w + $slack -and $r.Bottom -le $h + $slack) }
function Inter($a, $b) { $x = [Drawing.RectangleF]::Intersect($a, $b); return ($x.Width -gt 1 -and $x.Height -gt 1) }

# בודק את התחנה הנוכחית; מחזיר רשימת בעיות (ריקה = תקין)
function StopProblems($m, $label) {
    $t = P $m 'Tour'
    $id = (P $m 'TourStopsNow')[(P $m 'TourAt')].Id
    $cs = $m.ClientSize
    $bad = @()
    $target = Call $m 'TourTarget' @([string]$id)
    $hole = (F $t 'HoleNow'); $bub = (F $t 'BubbleNow')
    if ($id -ne 'welcome') {
        if ($target.IsEmpty) { $bad += "$label/${id}: אין מה לסמן" }
        elseif (-not (RectIn $target $cs.Width $cs.Height 2)) { $bad += "$label/${id}: המסומן מחוץ לחלון $target" }
    }
    # החור יושב בדיוק על המסומן (עם השוליים של Pad) - לא על מקום ישן מלפני פריסה מחדש
    if ($id -ne 'welcome' -and -not $target.IsEmpty) {
        $pt = $target; $pd = [float][Math]::Round(6 * $Scale); $pt.Inflate($pd, $pd)
        if ([Math]::Abs($hole.X - $pt.X) -gt 1 -or [Math]::Abs($hole.Y - $pt.Y) -gt 1 -or [Math]::Abs($hole.Width - $pt.Width) -gt 1 -or [Math]::Abs($hole.Height - $pt.Height) -gt 1) {
            $bad += "$label/${id}: החור $hole לא על המסומן $pt" }
    }
    if ($bub.IsEmpty -or -not (RectIn $bub $cs.Width $cs.Height 0)) { $bad += "$label/${id}: הבועה מחוץ לחלון $bub" }
    # בתוך המסומן מותר רק כשאין מקום מסביב: מסומן שתופס כמעט את כל הגובה או הרוחב
    $huge = (-not $hole.IsEmpty) -and ($hole.Height -gt $cs.Height * 0.6 -or $hole.Width -gt $cs.Width * 0.75)
    if (-not $hole.IsEmpty -and (Inter $bub $hole) -and -not $huge) { $bad += "$label/${id}: הבועה מכסה את המסומן" }
    # תחנה של תפריט: התפריט האמיתי פתוח, לתצוגה בלבד, בתוך החלון ובתוך החור, פריט מודגש, והשכבה מעליו; בשאר - אין תפריט פתוח
    $pm = P $m 'TourMenuNow'
    if ($menuStops -contains $id) {
        if ($null -eq $pm) { $bad += "$label/${id}: התפריט לא נפתח" }
        else {
            $mr = $m.RectangleToClient($pm.Bounds); $mrf = New-Object Drawing.RectangleF $mr.X, $mr.Y, $mr.Width, $mr.Height
            if (-not (P $pm 'ShowOnly')) { $bad += "$label/${id}: התפריט לא במצב תצוגה" }
            if ((P $pm 'Mark') -lt 0) { $bad += "$label/${id}: אין פריט מודגש" }
            if (-not (RectIn $mrf $cs.Width $cs.Height 0)) { $bad += "$label/${id}: התפריט יוצא מהחלון $mr" }
            if (-not $hole.Contains($mrf)) { $bad += "$label/${id}: התפריט $mr לא בתוך החור $hole" }
            if (-not (Above $t.Handle $pm.Handle)) { $bad += "$label/${id}: השכבה לא מעל התפריט" }
            if ($pm.ContainsFocus -or [System.Windows.Forms.Form]::ActiveForm -eq $pm) { $bad += "$label/${id}: התפריט לקח את המיקוד" }
        }
    } elseif ($null -ne $pm) { $bad += "$label/${id}: נשאר תפריט פתוח" }
    # הכפתור של התפריט ״לחוץ״ רק בזמן שהתפריט שלו פתוח
    $pressed = @((F $m '_toolbarBtns') | Where-Object { $_.Checked } | ForEach-Object { $_.Text })
    $wantPressed = if ($menuStops -contains $id) { 1 } else { 0 }
    if ($pressed.Count -ne $wantPressed) { $bad += "$label/${id}: כפתורים לחוצים בסרגל: $($pressed -join ',')" }
    $btns = @((Call $t 'Buttons' @()))
    if ($btns.Count -eq 0) { $bad += "$label/${id}: אין כפתורים" }
    for ($i = 0; $i -lt $btns.Count; $i++) {
        $r = $btns[$i].Value
        $inner = $bub; $inner.Inflate(1, 1)
        if (-not $inner.Contains($r)) { $bad += "$label/${id}: הכפתור $($btns[$i].Key) יוצא מהבועה" }
        for ($j = $i + 1; $j -lt $btns.Count; $j++) { if (Inter $r $btns[$j].Value) { $bad += "$label/${id}: $($btns[$i].Key) על $($btns[$j].Key)" } }
    }
    return $bad
}

$autoDir = (TY 'MainForm').GetProperty('AutoSaveDir', $ST).GetValue($null, $null)

# ==================== 1. ממסך הפתיחה, בשלושה גדלים ====================
$sizes = @(@(940, 680), @(1260, 700), @(1900, 1000))
foreach ($sz in $sizes) {
    $w = [int][Math]::Round($sz[0] * $Scale); $h = [int][Math]::Round($sz[1] * $Scale)
    $tag = "$($sz[0])x$($sz[1])"
    $m = NewMain $w $h
    $hero = F $m '_hero'
    Check "$tag מסך הפתיחה גלוי לפני הסיור" $hero.Visible ''
    Logs-On
    Call $m 'StartTour' @($false) | Out-Null; Pump 40
    $stops = P $m 'TourStopsNow'
    $n = $stops.Count
    Check "$tag הסיור התחיל, $N תחנות (פתיחה + $($N - 1))" ((P $m 'TourActive') -and $n -eq $N) "$n"
    $t = P $m 'Tour'
    Check "$tag בפתיחה: הכול מוחשך, הבועה באמצע, ״מתחילים״ ו״לא עכשיו״" ((F $t 'HoleNow').IsEmpty -and (Ids $m) -eq 'start,later' -or (Ids $m) -eq 'voice,start,later') (Ids $m)
    $probs = @(StopProblems $m $tag)
    Shot $m (Join-Path $shots ("tour-$look-$($sz[0])-00-welcome.png"))
    Press $m 'start'
    $live = @(); $demoAt = @()
    for ($i = 1; $i -lt $n; $i++) {
        if ((P $m 'TourAt') -ne $i) { $probs += "$tag/${i}: התחנה לא התקדמה (נמצא ב-$(P $m 'TourAt'))"; break }
        $probs += @(StopProblems $m $tag)
        if ((P $t 'HoleLive')) { $live += $stops[$i].Id }
        if (P $m 'TourDemoOpen') { $demoAt += $i }
        Shot $m (Join-Path $shots ("tour-$look-$($sz[0])-{0:00}-{1}.png" -f $i, $stops[$i].Id))
        if ($i -lt $n - 1) { Press $m 'next' }
    }
    Logs-Off
    Check "$tag כל התחנות: מסומן, בועה וכפתורים במקום" ($probs.Count -eq 0) ("`n     " + ($probs -join "`n     "))
    Check "$tag אין טקסט חתוך ואין עברית הפוכה" ($clip.Count -eq 0 -and $bidi.Count -eq 0) (($clip + $bidi) -join ' | ')
    Check "$tag רק הנגן ו״כתובית חדשה״ פתוחים ללחיצה" (($live -join ',') -eq 'player,add') ($live -join ',')
    Check "$tag קובץ הדוגמה פתוח מהתחנה השנייה עד הסוף" ($demoAt.Count -eq $n - 2 -and $demoAt[0] -eq 2) ($demoAt -join ',')
    Check "$tag בתחנה האחרונה: ״סיום״, בלי ״יציאה״" ((Ids $m) -match '^(voice,)?next,prev$') (Ids $m)
    # גודל החלון משתנה באמצע: החור הולך עם המסומן - כאן תחנה עם תפריט פתוח (הכפתור בסרגל זז עם רוחב החלון, והתפריט איתו)
    while ((P $m 'TourAt') -gt 1 -and (P $m 'TourStopsNow')[(P $m 'TourAt')].Id -ne 'translate') { Press $m 'prev' }
    $m.ClientSize = New-Object Drawing.Size ([int]($w * 0.92)), $h
    Pump 80
    $pmN = P $m 'TourMenuNow'
    $tg = Call $m 'TourTarget' @('translate'); $tg.Inflate([float][Math]::Round(6 * $Scale), [float][Math]::Round(6 * $Scale))
    $hn = (F $t 'HoleNow')
    # התפריט צמוד לכפתור במקום החדש: מתחתיו, ומיושר לקצה שלו בכיוון הקריאה (ימין בעברית, שמאל באנגלית)
    $sb = $m.RectangleToClient((F $m '_toolbarBtns')[2].RectangleToScreen((F $m '_toolbarBtns')[2].ClientRectangle))
    $glued = $false
    if ($pmN) { $mr = $m.RectangleToClient($pmN.Bounds)
        $edge = if ($Lang -eq 'en') { [Math]::Abs($mr.Left - $sb.Left) } else { [Math]::Abs($mr.Right - $sb.Right) }
        $glued = $edge -le 1 -and $mr.Top -ge $sb.Bottom -and $mr.Top -le $sb.Bottom + 8 }
    Check "$tag החלון קטן - התפריט צמוד לכפתור, והחור עליו" ($glued -and [Math]::Abs($hn.X - $tg.X) -le 1 -and [Math]::Abs($hn.Width - $tg.Width) -le 1 -and [Math]::Abs($hn.Height - $tg.Height) -le 1) "$sb / $(if ($pmN) { $m.RectangleToClient($pmN.Bounds) }) / $hn / $tg"
    Check "$tag החלון קטן - הבועה עדיין בתוכו" (RectIn (F $t 'BubbleNow') $m.ClientSize.Width $m.ClientSize.Height 0) "$((F $t 'BubbleNow'))"
    $m.ClientSize = New-Object Drawing.Size $w, $h
    Pump 40
    # מזעור ושחזור בתחנה עם תפריט: נסגר, וחוזר (בהרצה אמיתית לא חזר - באירוע השחזור החלון עוד ״ממוזער״)
    $m.WindowState = [System.Windows.Forms.FormWindowState]::Minimized; Pump 200
    $closedMin = -not (MenuOpen $m)
    $m.WindowState = [System.Windows.Forms.FormWindowState]::Normal; Pump 700
    Check "$tag מזעור ושחזור בתחנה עם תפריט - נסגר, וחוזר" ($closedMin -and (MenuOpen $m) -and @(StopProblems $m $tag).Count -eq 0) "$closedMin / $(MenuOpen $m) / $(@(StopProblems $m $tag) -join '; ')"
    # סיום באמצע תחנה עם תפריט - התפריט נסגר עם הסיור
    $pmE = P $m 'TourMenuNow'
    Call $m 'EndTour' @() | Out-Null; Pump 40
    Check "$tag סיום בתחנה עם תפריט - התפריט נסגר" ($null -ne $pmE -and $pmE.IsDisposed -and -not (MenuOpen $m)) ''
    CloseMain $m
}

# ==================== 2. קובץ הדוגמה: מה נפתח ומה לא נוגע ====================
$m = NewMain ([int](1260 * $Scale)) ([int](700 * $Scale))
$hero = F $m '_hero'; $doc = F $m '_doc'
Call $m 'StartTour' @($false) | Out-Null; Pump 30
Press $m 'start'
$mi0 = F $m '_mi'
Check 'בתחנה ״מתחילים כאן״ - עדיין מסך הפתיחה, בלי קובץ' ($hero.Visible -and $null -eq $mi0 -and -not (P $m 'TourDemoOpen')) ''
Press $m 'next'
$mi = F $m '_mi'
Check 'הבא: קובץ הדוגמה נפתח (וידאו וקול, בלי ffmpeg)' ((P $m 'TourDemoOpen') -and $null -ne $mi -and $mi.HasVideo -and -not $hero.Visible) ''
Check 'בקובץ הדוגמה 10 כתוביות, ואחת באמצע נבחרה' ($doc.Cues.Count -eq 10 -and $doc.Cues[4].Selected) "$($doc.Cues.Count)"
Check 'קובץ הדוגמה לא ״השתנה״ ולא נכנס ל״נפתחו לאחרונה״' (-not $doc.Dirty -and $recent.Count -eq 1 -and $recent[0] -eq 'C:\nowhere\lecture.mp4') "$($recent -join ';')"
$wave = F $m '_wave'
Check 'פס הקול של הדוגמה מוכן מיד' ($null -ne $wave -and $wave.Ready) ''
# נגינה בלי מנוע: השעון זז
$eng = F $m '_engine'
$p0 = $eng.Position
$eng.Play(); Pump 400; $eng.Pause()
Check 'הנגן מנגן את הדוגמה (השעון זז)' ($eng.Position -gt $p0 + 150) "$p0 -> $($eng.Position)"
# ״כתובית חדשה כאן״ באמת עובדת על הדוגמה - ואין גיבוי
Press $m 'next'
Check 'בתחנה ״כתובית חדשה״ החור פתוח ללחיצה' ((P (P $m 'Tour') 'HoleLive')) ''
Call $m 'Seek' @([long]1000) | Out-Null
Call $m 'NewCueAtPlayhead' @() | Out-Null     # מה שהכפתור עושה
Pump 30
Check '״כתובית חדשה״ בדוגמה מוסיפה כתובית' ($doc.Cues.Count -eq 11 -and $doc.Dirty) "$($doc.Cues.Count)"
$before = @(Get-ChildItem $autoDir -Filter '*.subtext' -ErrorAction SilentlyContinue).Count
Call $m 'AutoSave' @() | Out-Null
$af = P $m 'AutoSaveFile'
Check 'אין גיבוי לקובץ הדוגמה' (-not (Test-Path $af)) $af
# מקשים
Check 'רווח עובר לחלון (מנגן)' (-not (Key $m 'Space')) ''
Check 'Ctrl+O לא נפתח באמצע הסיור' (Key $m 'Control, O') ''
Check 'Ctrl+N עובד בדוגמה' (-not (Key $m 'Control, N')) ''
Check 'F5 לא פועל באמצע הסיור' (Key $m 'F5') ''
$at = P $m 'TourAt'
$fwd = if ($Lang -eq 'en') { 'Right' } else { 'Left' }; $back = if ($Lang -eq 'en') { 'Left' } else { 'Right' }
# ״כתובית חדשה״ שם את הסמן בתיבת הטקסט - שם החיצים מזיזים את הסמן, לא את הסיור (נבדק כאן)
Check 'בתיבת הטקסט החיצים לא מזיזים את הסיור' (-not (Key $m $fwd) -and (P $m 'TourAt') -eq $at -or -not [bool](P $m 'InTextBox')) ''
$m.ActiveControl = (F $m '_list'); Pump 10
[void](Key $m $fwd); Pump 20
Check "החץ בכיוון הקריאה ($fwd) - הבא" ((P $m 'TourAt') -eq $at + 1) "$at -> $(P $m 'TourAt')"
[void](Key $m $back); Pump 20
Check "החץ ההפוך - הקודם" ((P $m 'TourAt') -eq $at) "$(P $m 'TourAt')"
[void](Key $m 'Enter'); Pump 20
Check 'Enter - הבא' ((P $m 'TourAt') -eq $at + 1) ''
# הקודם עד ״מתחילים כאן״: הדוגמה נסגרת ומסך הפתיחה חוזר
while ((P $m 'TourAt') -gt 1) { Press $m 'prev' }
Check 'חזרה ל״מתחילים כאן״: הדוגמה נסגרה, מסך הפתיחה חזר, בלי כתוביות' (-not (P $m 'TourDemoOpen') -and $hero.Visible -and $null -eq (F $m '_mi') -and $doc.Cues.Count -eq 0 -and -not $doc.Dirty) ''
Check '״הקודם״ לא מופיע בתחנה הראשונה' ((Ids $m) -notmatch 'prev') (Ids $m)
# יציאה באמצע: התחנה נשמרת, הזרקור עובר ל״?״
Press $m 'next'; Press $m 'next'; Press $m 'next'
$at = P $m 'TourAt'
[void](Key $m 'Escape'); Pump 30
$t = P $m 'Tour'
$help = Call $m 'TourTarget' @('help')
$hc = New-Object Drawing.PointF ($help.X + $help.Width / 2), ($help.Y + $help.Height / 2)
Check 'Esc - יציאה: הזרקור על ״?״ במסך הפתיחה' ($hero.Visible -and (F $t 'HoleNow').Contains($hc) -and (Ids $m) -match 'done') "$((F $t 'HoleNow')) / $help"
Check 'ביציאה התחנה נשמרה בהגדרות ובקובץ' ((GetS 'TourStep') -eq $at -and (DiskVal 'tourstep') -eq "$at") "$(GetS 'TourStep') / $(DiskVal 'tourstep')"
Check 'ביציאה הדוגמה נסגרה' (-not (P $m 'TourDemoOpen') -and $doc.Cues.Count -eq 0 -and -not $doc.Dirty) ''
Press $m 'done'
Check '״הבנתי״ - הסיור נסגר' (-not (P $m 'TourActive')) ''
# חזרה: ״להמשיך מאיפה שעצרתי״
Call $m 'StartTour' @($false) | Out-Null; Pump 30
Check 'בחזרה: ״להמשיך מאיפה שעצרתי״, ״להתחיל מההתחלה״, ״לא עכשיו״' ((Ids $m) -match '^(voice,)?resume,restart,later$') (Ids $m)
Press $m 'resume'
Check '״להמשיך״ - אותה תחנה, עם הדוגמה' ((P $m 'TourAt') -eq $at -and (P $m 'TourDemoOpen')) "$(P $m 'TourAt')"
# סגירת החלון באמצע: נזכר, ובלי ״לשמור?״ על הדוגמה
Press $m 'next'
$at = P $m 'TourAt'
$m.Close(); Pump 40
Check 'סגירת החלון באמצע: החלון נסגר (בלי ״לשמור?״) והתחנה נשמרה' ($m.IsDisposed -and (GetS 'TourStep') -eq $at -and (DiskVal 'tourstep') -eq "$at") "$(GetS 'TourStep')"
try { $m.Dispose() } catch { }
# עד הסוף: ״סיום״ מאפס את התחנה
$m = NewMain ([int](1260 * $Scale)) ([int](700 * $Scale))
$hero = F $m '_hero'; $doc = F $m '_doc'
Call $m 'StartTour' @($false) | Out-Null; Pump 30
Press $m 'restart'
Check '״להתחיל מההתחלה״ - התחנה הראשונה' ((P $m 'TourAt') -eq 1) ''
# יציאה בתחנה עם תפריט: התפריט נסגר; ובחזרה לאותה תחנה - נפתח שוב
while ((P $m 'TourAt') -lt $N - 1 -and (P $m 'TourStopsNow')[(P $m 'TourAt')].Id -ne 'auto') { Press $m 'next' }
Check 'בתחנה ״כתוביות בלי להקליד״ - תפריט הכתוביות פתוח' (MenuOpen $m) ''
Press $m 'next'
Check 'בתחנה הבאה - תפריט חדש במקומו (תזמון)' ((MenuOpen $m) -and (P (P $m 'TourMenuNow') 'Mark') -ge 0) ''
Press $m 'prev'
[void](Key $m 'Escape'); Pump 30
Check 'Esc בתחנה עם תפריט - התפריט נסגר' (-not (MenuOpen $m) -and (P $m 'TourActive')) ''
Press $m 'done'
Call $m 'StartTour' @($false) | Out-Null; Pump 30
Press $m 'resume'
Check '״להמשיך״ לתחנה עם תפריט - התפריט נפתח שוב' ((P $m 'TourStopsNow')[(P $m 'TourAt')].Id -eq 'auto' -and (MenuOpen $m)) "$((P $m 'TourStopsNow')[(P $m 'TourAt')].Id)"
while ((P $m 'TourAt') -lt $N - 1) { Press $m 'next' }
Press $m 'next'
Check '״סיום״: הסיור נסגר, הדוגמה נסגרה, מסך הפתיחה חזר' (-not (P $m 'TourActive') -and -not (P $m 'TourDemoOpen') -and $hero.Visible -and $doc.Cues.Count -eq 0 -and -not $doc.Dirty) ''
Check '״סיום״ מאפס את התחנה (הפעם הבאה - מההתחלה)' ((GetS 'TourStep') -eq 0 -and (DiskVal 'tourstep') -eq '0') "$(DiskVal 'tourstep')"
Check '״נפתחו לאחרונה״ לא השתנה בכל הסיור' ($recent.Count -eq 1 -and $recent[0] -eq 'C:\nowhere\lecture.mp4') ''
Check 'אין קובץ גיבוי חדש' (@(Get-ChildItem $autoDir -Filter '*.subtext' -ErrorAction SilentlyContinue).Count -le $before) ''

# ההצעה: ״לא עכשיו״ בפתיחה הראשונה - לא מציעים שוב
Call $m 'StartTour' @($true) | Out-Null; Pump 30
Check 'הצעה: נרשם שהוצע (בזיכרון ובקובץ)' ((GetS 'TourOffered') -and (DiskVal 'touroffered') -eq '1') "$(DiskVal 'touroffered')"
[void](Key $m 'Escape'); Pump 20
$t = P $m 'Tour'
Check '״לא עכשיו״ - הזרקור על ״?״, ״אפשר להתחיל אותו בכל זמן״' ((Ids $m) -eq 'done' -or (Ids $m) -eq 'voice,done') (Ids $m)
[void](Key $m 'Enter'); Pump 20
Check 'Enter - ״הבנתי״' (-not (P $m 'TourActive')) ''

# הקראה: בלי קול בשפה הזאת אין מתג; עם קול - כבוי עד שמדליקים, ונשמר
$TV = TY 'TourVoice'
$avail = [bool]$TV.GetProperty('Available', $ST).GetValue($null, $null)
Call $m 'StartTour' @($false) | Out-Null; Pump 30
if ($avail) {
    Check 'הקראה: כבויה בברירת מחדל, יש מתג' (-not (P $m 'Tour').VoiceOn -and (Ids $m) -match '^voice,') (Ids $m)
    Press $m 'voice'
    Press $m 'restart'
    $said = [string]$TV.GetField('LastSaid', $ST).GetValue($null)
    Check 'הקראה: הודלקה, נשמרה, ומקריאה את התחנה' ((P $m 'Tour').VoiceOn -and (DiskVal 'tourvoice') -eq '1' -and $said.Length -gt 5) $said
    Press $m 'voice'
} else {
    Check 'הקראה: אין קול בשפה הזאת - אין מתג' ((Ids $m) -notmatch 'voice') (Ids $m)
    Check 'הקראה: לא נשמרה דלוקה' ((DiskVal 'tourvoice') -ne '1') ''
}
Call $m 'EndTour' @() | Out-Null; Pump 30
CloseMain $m

# ==================== 3. כשקובץ של המשתמש פתוח ====================
$m = NewMain ([int](1260 * $Scale)) ([int](700 * $Scale))
$hero = F $m '_hero'; $doc = F $m '_doc'
$cueT = TY 'Cue'
foreach ($k in 0..2) { $c = [Activator]::CreateInstance($cueT); $c.Start = 1000 + $k * 3000; $c.End = 3000 + $k * 3000; $c.Text = "שורה $k"; $doc.Cues.Add($c) }
Call $m 'SyncAfterDocChange' @() | Out-Null; Pump 40
Check 'עם כתוביות פתוחות - מסך העבודה' (-not $hero.Visible) ''
$doc.Dirty = $true
Logs-On
Call $m 'StartTour' @($false) | Out-Null; Pump 30
$stops = P $m 'TourStopsNow'
Check 'בלי מסך הפתיחה: ״פתיחה״ במקום ״מתחילים כאן״' ($stops[1].Id -eq 'open' -and $stops.Count -eq $N) $stops[1].Id
Press $m 'start'
$probs = @(); $live = 0
for ($i = 1; $i -lt $N; $i++) {
    $probs += @(StopProblems $m 'file')
    if ((P (P $m 'Tour') 'HoleLive')) { $live++ }
    if (P $m 'TourDemoOpen') { $probs += "file/${i}: נפתח קובץ דוגמה" }
    Shot $m (Join-Path $shots ("tour-$look-file-{0:00}-{1}.png" -f $i, $stops[$i].Id))
    if ($i -lt $N - 1) { Press $m 'next' }
}
Logs-Off
Check 'קובץ פתוח: כל התחנות במקום, בלי דוגמה' ($probs.Count -eq 0) ("`n     " + ($probs -join "`n     "))
Check 'קובץ פתוח: שום תחנה לא פתוחה ללחיצה' ($live -eq 0) "$live"
Check 'קובץ פתוח: אין טקסט חתוך ואין עברית הפוכה' ($clip.Count -eq 0 -and $bidi.Count -eq 0) (($clip + $bidi) -join ' | ')
Press $m 'next'
Check 'קובץ פתוח: אחרי הסיור הכתוביות במקומן, ועדיין ״שונו״' (-not (P $m 'TourActive') -and $doc.Cues.Count -eq 3 -and $doc.Cues[1].Text -eq 'שורה 1' -and $doc.Dirty -and -not $hero.Visible) ''
$doc.Dirty = $false
CloseMain $m

# ==================== 4. הכפתור בעזרה ובהגדרות ====================
foreach ($dn in 'HelpDlg', 'SettingsDlg') {
    $dt = TY $dn
    $fld = if ($dt) { $dt.GetField('TourWanted', $IN) } else { $null }
    Check "$dn - יש ״סיור מודרך״" ($null -ne $fld) ''
}

$S.GetField('FileOverride', $ST).SetValue($null, $null)
$realHash2 = if (Test-Path $realIni) { (Get-FileHash $realIni).Hash } else { '' }
Check 'ההגדרות האמיתיות של המשתמש לא נגעו' ($realHash -eq $realHash2) ''
try { Remove-Item -Recurse -Force $work } catch { }
Write-Host ("  shots: " + $shots + "\tour-$look-*.png")
Write-Host ''
Write-Host ("{0} passed, {1} failed" -f $pass, $fail)
if ($fail -gt 0) { exit 1 }
