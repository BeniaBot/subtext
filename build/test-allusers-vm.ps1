# The all-users install (/allusers, Active Setup) on a clean Hyper-V machine - what the ISO project asked for
# (D:\Claude\_research\subtext-handoff\REQUEST-allusers-2026-12-06.md). Read D:\Claude\vm\README.md first.
#   build\test-allusers-vm.ps1 [-VMName csharf-home] [-Checkpoint clean-home]
# It writes HKLM and Program Files, so it runs only inside the machine - never on this computer.
# The machine must be Off (a Saved one belongs to someone's work); it ends restored to the checkpoint and off.
# ASCII only (Windows PowerShell 5.1 reads a BOM-less script as ANSI); Hebrew names are built from char codes.
#
#  A  "tester" (signed in, administrator) already has Subtext for himself: /S, no desktop shortcut.
#  B  /S /desktop /allusers NOT elevated -> exit 1, nothing written.
#  C  elevated, twice -> exit 0: the shared copy, the HKLM values; nothing new in tester's own profile.
#  D  a NEW standard user (Hebrew name) signs in for the first time -> Active Setup installs Subtext for him,
#     desktop shortcut included; how long it held up his sign-in; Subtext really starts for him.
#  E  he signs in again after a "user-side update" -> no second run, the update stays.
#  F  tester signs in again -> Active Setup runs for him, finds his own install and leaves it alone.
#  G  /uninstall /allusers from another copy -> the HKLM key and Program Files\Subtext are gone, users keep theirs.
#  H  /allusers again, then /uninstall /allusers run FROM the shared copy -> deleted at the restart.
#  I  after H, a second new user signs in -> nothing is installed for him.
# Report: %TEMP%\subtext-allusers-<time>\report.txt (+ screenshots).
param(
  [string]$VMName = 'csharf-home',
  [string]$Checkpoint = 'clean-home',
  [string]$Setup = (Join-Path (Split-Path $PSScriptRoot -Parent) 'dist\Subtext-Setup.exe')
)
$ErrorActionPreference = 'Stop'
. 'D:\Claude\vm\vmtools.ps1'
$out = Join-Path $env:TEMP ('subtext-allusers-' + (Get-Date -Format 'MMdd-HHmm'))
New-Item -ItemType Directory -Force $out | Out-Null
$log = Join-Path $out 'report.txt'
$script:pass = 0; $script:fail = 0
function Say([string]$s) { $line = '{0:HH:mm:ss}  {1}' -f (Get-Date), $s; Add-Content -LiteralPath $log -Value $line -Encoding UTF8; Write-Host $line }
function Check([string]$n, $ok, [string]$d = '') { if ($ok) { $script:pass++; Say "  ok    $n   $d" } else { $script:fail++; Say "  FAIL  $n   $d" } }
function Shot([string]$name) { try { Save-BenchScreen $VMName (Join-Path $out ($name + '.png')) | Out-Null } catch { } }

$adm = Get-BenchCred -Setup                      # TESTPC\tester, administrator, Test1234!
$new1 = -join [char[]](0x05D7, 0x05D3, 0x05E9)   # "new"
$new2 = -join [char[]](0x05E9, 0x05E0, 0x05D9)   # "second"
$shared = 'C:\Program Files\Subtext\Setup\Subtext-Setup.exe'
$asKey = 'HKLM:\SOFTWARE\Microsoft\Active Setup\Installed Components\Subtext'
$setupHash = (Get-FileHash $Setup).Hash
$appHash = (Get-FileHash (Join-Path (Split-Path $Setup -Parent) 'Subtext.exe')).Hash
Say "setup under test: $Setup  sha256 $setupHash"

$vm = Get-VM $VMName
if ($vm.State -ne 'Off') { throw "$VMName is $($vm.State) - this test only takes a machine that is Off" }
if ((Get-PSDrive D).Free -lt 20GB) { throw 'less than 20 GB free on D' }

# PowerShell Direct sometimes refuses a good credential for a moment right after someone signs in
# ("The credential is invalid", 7.12, 10 s after the same credential worked) - so a few tries.
function G([scriptblock]$sb, [object[]]$a = @()) {
  for ($t = 1; ; $t++) {
    try { return Invoke-Command -VMName $VMName -Credential $adm -ScriptBlock $sb -ArgumentList $a -ErrorAction Stop }
    catch { if ($t -ge 6) { throw }; Start-Sleep -Seconds 10 }
  }
}

# Wait until $who has a desktop (explorer runs as him). Screenshots on the way if $shots is set.
function Wait-DesktopOf([string]$who, [string]$shots = '', [int]$Seconds = 600) {
  $sw = [Diagnostics.Stopwatch]::StartNew(); $ok = $false; $i = 0
  do {
    Start-Sleep -Seconds 4
    if ($shots) { Shot ('{0}-{1:00}' -f $shots, $i); $i++ }
    try {
      $owners = Invoke-Command -VMName $VMName -Credential $adm -ErrorAction Stop { @(Get-Process explorer -IncludeUserName -ErrorAction SilentlyContinue | ForEach-Object UserName) -join ',' }
      $ok = $owners -like "*$who*"
    } catch { $ok = $false }
  } while (-not $ok -and $sw.Elapsed.TotalSeconds -lt $Seconds)
  if (-not $ok) { throw "the desktop of $who did not come up" }
  [int]$sw.Elapsed.TotalSeconds
}

# Something on the desktop of the signed-in tester, elevated or not; returns the exit code.
function Run-Tester([string]$exe, [string]$arg, [switch]$Limited, [int]$Wait = 300) {
  $r = G {
    param($exe, $arg, $wait, $user, $lvl)
    $a = New-ScheduledTaskAction -Execute $exe -Argument $arg
    $p = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel $lvl
    $name = 'bench-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
    $s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero)
    Register-ScheduledTask -TaskName $name -Action $a -Principal $p -Settings $s | Out-Null
    Start-ScheduledTask -TaskName $name
    $sw = [Diagnostics.Stopwatch]::StartNew()
    do { Start-Sleep -Milliseconds 500; $st = (Get-ScheduledTask -TaskName $name).State } while ($st -eq 'Running' -and $sw.Elapsed.TotalSeconds -lt $wait)
    $info = Get-ScheduledTaskInfo -TaskName $name
    Unregister-ScheduledTask -TaskName $name -Confirm:$false
    $info.LastTaskResult
  } @($exe, $arg, $Wait, $adm.UserName, $(if ($Limited) { 'Limited' } else { 'Highest' }))
  [int]$r
}

function Boot { try { Invoke-Command -VMName $VMName -Credential $adm -ErrorAction Stop { (Get-CimInstance Win32_OperatingSystem).LastBootUpTime.Ticks } } catch { 0 } }

# Measured 7.12: right after the checkpoint is restored, csharf-home restarts once by itself (~30 s in) and
# refuses the credential on and off until ~110 s. A step started in that window fails for no reason of ours.
# So after every start: the same boot, answering, 6 times in a row (~50 s).
function Settle([int]$Seconds = 600) {
  $sw = [Diagnostics.Stopwatch]::StartNew(); $last = 0; $same = 0
  while ($sw.Elapsed.TotalSeconds -lt $Seconds) {
    Start-Sleep -Seconds 8
    $b = Boot
    if ($b -ne 0 -and $b -eq $last) { $same++ } else { $same = 0 }
    $last = $b
    if ($same -ge 6) { return [int]$sw.Elapsed.TotalSeconds }
  }
  throw 'the machine did not settle'
}

# Auto-logon as $user and restart; returns once the machine has really been through a restart (otherwise the
# old desktop of the same user could pass for the new one).
function Switch-To([string]$user) {
  $before = Boot
  G {
    param($u)
    $wl = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
    Set-ItemProperty $wl -Name AutoAdminLogon -Value '1'; Set-ItemProperty $wl -Name DefaultUserName -Value $u
    Set-ItemProperty $wl -Name DefaultPassword -Value 'Test1234!'; Set-ItemProperty $wl -Name DefaultDomainName -Value $env:COMPUTERNAME
    Remove-ItemProperty $wl -Name AutoLogonCount -ErrorAction SilentlyContinue
  } @($user)
  # Once, and not through G: the session may die with the restart, and a retry would land in the restart
  try { Invoke-Command -VMName $VMName -Credential $adm -ErrorAction Stop { Restart-Computer -Force } } catch { }
  $sw = [Diagnostics.Stopwatch]::StartNew()
  do { Start-Sleep -Seconds 5; $now = Boot } while (($now -eq 0 -or $now -eq $before) -and $sw.Elapsed.TotalSeconds -lt 600)
  if ($now -eq 0 -or $now -eq $before) { throw "no restart into $user" }
}

function New-User([string]$name) {
  G {
    param($n)
    $pw = ConvertTo-SecureString 'Test1234!' -AsPlainText -Force
    New-LocalUser -Name $n -Password $pw -FullName $n -PasswordNeverExpires | Out-Null
    $users = (Get-LocalGroup -SID 'S-1-5-32-545').Name
    Add-LocalGroupMember -Group $users -Member $n -ErrorAction SilentlyContinue
    $pol = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System'
    if (-not (Test-Path $pol)) { New-Item $pol | Out-Null }
    Set-ItemProperty $pol -Name EnableFirstLogonAnimation -Value 0 -Type DWord
  } @($name)
}

# Everything about one user's Subtext, read as the administrator. HKU\<sid> only while he is signed in.
$stateOf = {
  param($name)
  $sid = (Get-LocalUser -Name $name).SID.Value
  $prof = (Get-CimInstance Win32_UserProfile | Where-Object SID -eq $sid).LocalPath
  $app = Join-Path $prof 'AppData\Local\Programs\Subtext'
  $exe = Join-Path $app 'Subtext.exe'
  $hku = "Registry::HKEY_USERS\$sid"
  $as = Get-ItemProperty "$hku\Software\Microsoft\Active Setup\Installed Components\Subtext" -ErrorAction SilentlyContinue
  $rv = Get-ItemProperty "$hku\Software\SubtitleStudio" -ErrorAction SilentlyContinue
  $mk = Join-Path $app 'installed.txt'
  $lg = Join-Path $prof 'AppData\Local\Temp\substudio-setup.log'
  [pscustomobject]@{
    Profile = $prof; Sid = $sid
    Exe = (Test-Path $exe)
    ExeHash = $(if (Test-Path $exe) { (Get-FileHash $exe).Hash } else { '' })
    ExeTime = $(if (Test-Path $exe) { (Get-Item $exe).LastWriteTimeUtc.Ticks } else { 0 })
    Uninst = (Test-Path (Join-Path $app 'uninstall.exe'))
    Marker = $(if (Test-Path $mk) { [string](Get-Content $mk -Encoding UTF8 | Where-Object { $_ -like 'version=*' }) } else { '' })
    Desk = (Test-Path (Join-Path $prof 'Desktop\Subtext.lnk'))
    Start = (Test-Path (Join-Path $prof 'AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Subtext.lnk'))
    Loaded = (Test-Path $hku)
    RegVer = $(if ($rv) { [string]$rv.Version } else { '' })
    AsVer = $(if ($as) { [string]$as.Version } else { '' })
    Assoc = (Test-Path "$hku\Software\Classes\.subtext")
    Log = @($(if (Test-Path $lg) { Get-Content $lg -Encoding UTF8 } else { @() }))
  }
}
function State([string]$name) { G $stateOf @($name) }
$machine = {
  param($shared, $key)
  $k = Get-ItemProperty $key -ErrorAction SilentlyContinue
  $pend = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager' -Name PendingFileRenameOperations -ErrorAction SilentlyContinue).PendingFileRenameOperations
  [pscustomobject]@{
    Shared = (Test-Path $shared)
    SharedHash = $(if (Test-Path $shared) { (Get-FileHash $shared).Hash } else { '' })
    Folder = (Test-Path 'C:\Program Files\Subtext')
    Key = [bool]$k
    Stub = $(if ($k) { [string]$k.StubPath } else { '' })
    Ver = $(if ($k) { [string]$k.Version } else { '' })
    IsInst = $(if ($k) { [int]$k.IsInstalled } else { -1 })
    Wow = (Test-Path 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Active Setup\Installed Components\Subtext')
    Pending = (@($pend) -join ' | ')
  }
}
function Machine { G $machine @($shared, $asKey) }

# Seconds from "start" to the result in the last Active Setup run of a setup log.
function StubSeconds($lines) {
  $s = @($lines | Where-Object { $_ -match 'start: .*/activesetup' }) | Select-Object -Last 1
  $e = @($lines | Where-Object { $_ -match 'silent install ok|already installed for this user' }) | Select-Object -Last 1
  if (-not $s -or -not $e) { return -1 }
  $f = 'yyyy-MM-dd HH:mm:ss'
  ([datetime]::ParseExact($e.Substring(0, 19), $f, $null) - [datetime]::ParseExact($s.Substring(0, 19), $f, $null)).TotalSeconds
}
function Starts($lines) { @($lines | Where-Object { $_ -match ' start: ' }).Count }

try {
  Say "=== reset: $VMName <- $Checkpoint ==="
  Restore-VMSnapshot -VMName $VMName -Name $Checkpoint -Confirm:$false
  # clean-home was taken in the middle of a shutdown (its System log: event 1074 at 23:57:49 on 17.11, the checkpoint
  # a few seconds later). Resumed, the machine finishes that shutdown on its own a minute later, in the middle of the
  # test - and a restart into the new user then came up as tester. A cold boot from the same disk has none of that.
  if ((Get-VM $VMName).State -eq 'Saved') { Remove-VMSavedState -VMName $VMName }
  Get-VMIntegrationService -VMName $VMName | Where-Object { $_.Name -like 'Guest Service*' -and -not $_.Enabled } | Enable-VMIntegrationService
  Start-VM $VMName
  Say ("  desktop of tester after {0}s" -f (Wait-DesktopOf 'tester'))
  Say ("  settled after {0}s more" -f (Settle))
  Say ("  desktop of tester after {0}s" -f (Wait-DesktopOf 'tester'))
  Copy-VMFile -Name $VMName -SourcePath $Setup -DestinationPath 'C:\bench\Subtext-Setup.exe' -CreateFullPath -FileSource Host -Force
  Say ('  guest: ' + (G { (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').ProductName + ' ' + (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuild + ', ' + $env:COMPUTERNAME }))

  Say '=== A: tester already has Subtext for himself (/S, no desktop shortcut) ==='
  $c = Run-Tester 'C:\bench\Subtext-Setup.exe' '/S'
  $tA = State 'tester'
  Check 'A per-user install for tester' ($c -eq 0 -and $tA.Exe -and -not $tA.Desk -and $tA.Start) "exit $c, exe $($tA.Exe), desktop $($tA.Desk)"

  Say '=== B: /allusers NOT elevated ==='
  $c = Run-Tester 'C:\bench\Subtext-Setup.exe' '/S /desktop /allusers' -Limited
  $m = Machine
  Check 'B not elevated: exit 1, nothing in HKLM or Program Files' ($c -eq 1 -and -not $m.Key -and -not $m.Folder) "exit $c"
  Check 'B the log says why' ((State 'tester').Log -match 'needs an elevated run').Count "$(((State 'tester').Log | Select-Object -Last 1))"

  Say '=== C: /S /desktop /allusers elevated, twice ==='
  $c1 = Run-Tester 'C:\bench\Subtext-Setup.exe' '/S /desktop /allusers'
  $m1 = Machine
  $c2 = Run-Tester 'C:\bench\Subtext-Setup.exe' '/S /desktop /allusers'
  $m = Machine
  Check 'C exit 0 both times' ($c1 -eq 0 -and $c2 -eq 0) "$c1 / $c2"
  Check 'C the shared copy is this setup' ($m.Shared -and $m.SharedHash -eq $setupHash) $shared
  Check 'C Active Setup: StubPath' ($m.Stub -eq ('"' + $shared + '" /S /desktop /activesetup')) $m.Stub
  Check 'C Active Setup: Version 1,0,0,0 both times, IsInstalled 1' ($m1.Ver -eq '1,0,0,0' -and $m.Ver -eq '1,0,0,0' -and $m.IsInst -eq 1) "$($m1.Ver) -> $($m.Ver)"
  Check 'C 64-bit key only (no WOW6432Node copy)' (-not $m.Wow) ''
  $tC = State 'tester'
  Check 'C tester''s own install untouched by /allusers' ($tC.ExeTime -eq $tA.ExeTime -and -not $tC.Desk -and $tC.AsVer -eq '') "as-ver '$($tC.AsVer)'"
  # By SID: group names are Hebrew on this Windows. Write | Delete | ChangePermissions | TakeOwnership.
  $acl = G {
    $rules = (Get-Acl 'C:\Program Files\Subtext\Setup\Subtext-Setup.exe').GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])
    @($rules | Where-Object { $_.AccessControlType -eq 'Allow' -and ([int]$_.FileSystemRights -band 0xD0116) -ne 0 } | ForEach-Object { $_.IdentityReference.Value })
  }
  Say ("  who may change the shared copy: " + ((@($acl)) -join ', '))
  Check 'C ordinary users cannot replace the shared copy' (-not (@($acl) | Where-Object { $_ -in @('S-1-5-32-545', 'S-1-5-11', 'S-1-1-0', 'S-1-5-4') })) ''

  Say "=== D: a new standard user signs in for the first time ==="
  New-User $new1
  Switch-To $new1
  $secs = Wait-DesktopOf $new1 'D-logon'
  Say "  desktop of the new user after ${secs}s (boot included)"
  [void](Settle)
  Shot 'D-desktop'
  $n = State $new1
  Say ('  his setup log:'); $n.Log | ForEach-Object { Say "    $_" }
  Check 'D Subtext installed for him' ($n.Exe -and $n.Uninst -and $n.ExeHash -eq $appHash) $n.Profile
  Check 'D desktop and Start shortcuts' ($n.Desk -and $n.Start) "desktop $($n.Desk), start $($n.Start)"
  Check 'D his registry: version, .subtext' ($n.RegVer.Length -gt 0 -and $n.Assoc) "version $($n.RegVer)"
  Check 'D Active Setup marked done for him (1,0,0,0)' ($n.AsVer -eq '1,0,0,0') $n.AsVer
  $stub = StubSeconds $n.Log
  Check 'D held up his sign-in by (s)' ($stub -ge 0 -and $stub -le 60) ("$stub s")
  $run = G {
    param($who, $exe)
    $u = $env:COMPUTERNAME + '\' + $who
    $a = New-ScheduledTaskAction -Execute $exe
    $p = New-ScheduledTaskPrincipal -UserId $u -LogonType Interactive -RunLevel Limited
    $name = 'bench-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
    $s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero)
    Register-ScheduledTask -TaskName $name -Action $a -Principal $p -Settings $s | Out-Null
    Start-ScheduledTask -TaskName $name
    Start-Sleep -Seconds 25
    $ps = @(Get-Process Subtext -IncludeUserName -ErrorAction SilentlyContinue)
    $r = ($ps | ForEach-Object { $_.UserName + ' ' + $_.MainWindowTitle }) -join '; '
    Unregister-ScheduledTask -TaskName $name -Confirm:$false
    $r
  } @($new1, (Join-Path $n.Profile 'AppData\Local\Programs\Subtext\Subtext.exe'))
  Shot 'D-subtext-running'
  Check 'D Subtext starts for him' ($run -like "*$new1*") $run
  G { Get-Process Subtext -ErrorAction SilentlyContinue | Stop-Process -Force }

  Say '=== E: he signs in again after a user-side update ==='
  G {
    param($p, $sid)
    $mk = Join-Path $p 'AppData\Local\Programs\Subtext\installed.txt'
    (Get-Content $mk -Encoding UTF8) -replace '^version=.*', 'version=9.9.9' | Set-Content $mk -Encoding UTF8
    Set-ItemProperty "Registry::HKEY_USERS\$sid\Software\SubtitleStudio" -Name Version -Value '9.9.9'
  } @($n.Profile, $n.Sid)
  $startsBefore = Starts $n.Log
  Switch-To $new1
  Say ("  desktop after {0}s" -f (Wait-DesktopOf $new1))
  [void](Settle)
  $e = State $new1
  Check 'E no second run of the setup' ((Starts $e.Log) -eq $startsBefore) "starts $startsBefore -> $(Starts $e.Log)"
  Check 'E the update stays (9.9.9), exe untouched' ($e.Marker -eq 'version=9.9.9' -and $e.RegVer -eq '9.9.9' -and $e.ExeTime -eq $n.ExeTime) "$($e.Marker) / $($e.RegVer)"

  Say '=== F: tester signs in again ==='
  Switch-To 'tester'
  Say ("  desktop after {0}s" -f (Wait-DesktopOf 'tester'))
  [void](Settle)
  $tF = State 'tester'
  Say ('  last lines of his setup log:'); $tF.Log | Select-Object -Last 3 | ForEach-Object { Say "    $_" }
  Check 'F Active Setup ran for him and left his install alone' (($tF.Log -match 'already installed for this user').Count -ge 1 -and $tF.ExeTime -eq $tA.ExeTime) ''
  Check 'F no desktop shortcut forced on him' (-not $tF.Desk) ''
  Check 'F marked done for him too (1,0,0,0)' ($tF.AsVer -eq '1,0,0,0') $tF.AsVer

  Say '=== G: /uninstall /allusers from another copy ==='
  $c = Run-Tester 'C:\bench\Subtext-Setup.exe' '/uninstall /allusers'
  $m = Machine
  Check 'G exit 0; HKLM key and Program Files\Subtext gone' ($c -eq 0 -and -not $m.Key -and -not $m.Folder) "exit $c, key $($m.Key), folder $($m.Folder)"
  $g1 = State $new1; $gt = State 'tester'
  Check 'G users keep their own Subtext' ($g1.Exe -and $gt.Exe) ''

  Say '=== H: /allusers again, then /uninstall /allusers FROM the shared copy ==='
  $c1 = Run-Tester 'C:\bench\Subtext-Setup.exe' '/S /desktop /allusers'
  $c2 = Run-Tester $shared '/uninstall /allusers'
  $m = Machine
  Check 'H exit 0 both; key gone; the running copy waits for the restart' ($c1 -eq 0 -and $c2 -eq 0 -and -not $m.Key -and $m.Pending -match 'Subtext') $m.Pending

  Say '=== I: a second new user, after the restart ==='
  New-User $new2
  Switch-To $new2
  Say ("  desktop of the second new user after {0}s" -f (Wait-DesktopOf $new2))
  [void](Settle)
  $m = Machine
  Check 'H after the restart Program Files\Subtext is gone' (-not $m.Folder) ''
  $i = State $new2
  Check 'I nothing installed for him' (-not $i.Exe -and -not $i.Desk -and $i.AsVer -eq '' -and $i.Log.Count -eq 0) ''
  Shot 'I-desktop'
}
catch { $script:fail++; Say ("  ERROR  " + $_.Exception.Message + ' @ ' + $_.InvocationInfo.ScriptLineNumber) ; Shot 'error' }
finally {
  Say ("=== {0} passed, {1} failed ===" -f $script:pass, $script:fail)
  try {
    Stop-VM $VMName -TurnOff -Force
    Restore-VMSnapshot -VMName $VMName -Name $Checkpoint -Confirm:$false
    # A checkpoint taken while running comes back Saved; it was Off when we took it - leave it Off
    if ((Get-VM $VMName).State -eq 'Saved') { Remove-VMSavedState -VMName $VMName }
    Say ("restored $Checkpoint, machine " + (Get-VM $VMName).State)
  } catch { Say ('restore failed: ' + $_.Exception.Message) }
  Say "report: $log"
}
if ($script:fail -gt 0) { exit 1 }
