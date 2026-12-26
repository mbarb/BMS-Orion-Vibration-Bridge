# Installs the built setup on a disposable Windows machine (GitHub Actions) and checks
# a clean install and upgrades from earlier versions. It changes the current user's
# installation, so it refuses to run elsewhere.
param([Parameter(Mandatory)][string]$Setup, [Parameter(Mandatory)][string]$OldSetup)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'Run this only on a disposable GitHub Actions machine.' }

$name = 'BMS Orion Vibration Bridge'
$exe = 'BMS-Orion-Vibration.exe'
$app = Join-Path $env:LOCALAPPDATA $name
$test = "$app ViperAce Test"
$keys = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
$programs = [Environment]::GetFolderPath('Programs')
$desktop = [Environment]::GetFolderPath('DesktopDirectory')

function Check($condition, $what) { if (!$condition) { throw "FAILED: $what" }; Write-Host "ok: $what" }
function Run($file, $arguments) {
  $p = Start-Process $file -ArgumentList $arguments -PassThru
  if (!$p.WaitForExit(120000)) { $p.Kill(); throw "Timed out: $file" }
  if ($p.ExitCode -ne 0) { throw "Exit code $($p.ExitCode): $file" }
}
function Install($file) { Run $file '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' }
function Put($dir, $file, $text, $daysAgo) {
  New-Item -ItemType Directory -Force $dir | Out-Null
  Set-Content (Join-Path $dir $file) $text
  (Get-Item (Join-Path $dir $file)).LastWriteTime = (Get-Date).AddDays(-$daysAgo)
}
function Entries { @(Get-ChildItem $keys | Where-Object { $_.GetValue('DisplayName') -like "$name*" }) }

Write-Host '--- Clean install and uninstall'
Install $Setup
Check (Test-Path "$app\$exe") 'program installed'
Check ((Entries).Count -eq 1) 'one uninstall entry'
Run "$app\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
Check (!(Test-Path "$app\$exe")) 'program removed'
Check ((Entries).Count -eq 0) 'uninstall entry removed'

Write-Host '--- Upgrade from the published v0.6.1, with v0.4 and ViperAce Test leftovers'
Install $OldSetup
Check ((Get-Item "$app\$exe").VersionInfo.FileVersion -like '0.6.1*') 'v0.6.1 installed'
Put $app 'Profile.ini' 'Master=90' 5
Put $app 'ABDetent.ini' 'DetentEnabled=0' 1
Put $app 'Uninstall.exe' 'v0.4' 9
New-Item "$keys\BMSOrionVibration" -Force | New-ItemProperty -Name DisplayName -Value $name | Out-Null
# The published v0.6.3 setup only runs with dialogs, so recreate what it leaves behind.
Put $test $exe 'v0.6.3' 3
Put $test 'Uninstall.exe' 'v0.6.3' 3
Put $test 'Profile.ini' 'Master=40' 2
Put $test 'ABDetent.ini' 'DetentEnabled=1' 2
Put $test 'Devices.ini' "Throttle=QQ==`r`nJoystick=" 2
Put "$programs\$name ViperAce Test" 'Uninstall.lnk' 'x' 3
Put $desktop "$name ViperAce Test.lnk" 'x' 3
New-Item "$keys\BMSOrionVibrationViperAceTest" -Force | New-ItemProperty -Name DisplayName -Value "$name ViperAce Test" | Out-Null

Install $Setup
Check ((Get-Item "$app\$exe").VersionInfo.FileVersion -notlike '0.6.1*') 'upgraded in place'
Check ((Entries).Count -eq 1) 'one uninstall entry left'
Check ((Get-Content "$app\Profile.ini") -eq 'Master=40') 'newer ViperAce Test profile imported'
Check ((Get-Content "$app\Profile.ini.before-import") -eq 'Master=90') 'replaced profile kept as backup'
Check ((Get-Content "$app\ABDetent.ini") -eq 'DetentEnabled=0') 'newer regular AB calibration kept'
Check (Test-Path "$app\Devices.ini") 'confirmed motors imported'
Check (!(Test-Path "$app\Uninstall.exe")) 'v0.4 uninstaller removed'
Check (!(Test-Path "$test\$exe")) 'ViperAce Test program removed'
Check (Test-Path "$test\Profile.ini") 'ViperAce Test settings left as backup'
Check (!(Test-Path "$programs\$name ViperAce Test")) 'ViperAce Test Start menu folder removed'
Check (!(Test-Path "$desktop\$name ViperAce Test.lnk")) 'ViperAce Test desktop shortcut removed'

Write-Host '--- Installing again keeps the settings'
Set-Content "$app\Profile.ini" 'Master=55'
Install $Setup
Check ((Get-Content "$app\Profile.ini") -eq 'Master=55') 'settings kept'

Write-Host '--- The application starts'
$p = Start-Process "$app\$exe" -PassThru
Start-Sleep 5
$p.Refresh()
Check (!$p.HasExited -and $p.MainWindowTitle -like "$name v*") "window opened: $($p.MainWindowTitle)"
$p.Kill()
