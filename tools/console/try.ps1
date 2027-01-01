# Installs the package on this Windows machine the way the console does (package plus its dependencies), starts it and brings
# back its log, its own files and a picture of the screen. -Lines are the player's arguments (args.txt, see CMConsole.h). -Keys are
# pressed one after another, KeyEvery seconds apart, with a picture before each. -Away: away.ps1 takes over once the game is
# open, and what it found is in away.txt. Exit code: 0 right, 2 it never started, 3 it ended without the line -Done, 4 it was still
# running without that line when -Seconds were over (too slow or stuck: screen.png shows which).
param([Parameter(Mandatory)][string]$Package, [Parameter(Mandatory)][string]$Out, [string[]]$Lines = @(), [string]$Done = 'END', [int]$Seconds = 120, [string[]]$Keys = @(), [int]$KeyEvery = 10, [switch]$Away, [switch]$KeepInstalled)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
. "$PSScriptRoot\common.ps1"
$k = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock'
New-Item $k -Force | Out-Null
Set-ItemProperty $k AllowAllTrustedApps 1 -Type DWord
Set-ItemProperty $k AllowDevelopmentWithoutDevLicense 1 -Type DWord
Import-Module Appx -UseWindowsPowerShell -WarningAction SilentlyContinue
Import-Certificate -FilePath "$Package\test-certificate.cer" -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
$main = Get-ChildItem "$Package\*" -Include *.appx, *.msix | Select-Object -First 1
Add-Type -AssemblyName System.IO.Compression.FileSystem
$z = [IO.Compression.ZipFile]::OpenRead($main.FullName)
$r = [IO.StreamReader]::new($z.GetEntry('AppxManifest.xml').Open()); [xml]$m = $r.ReadToEnd(); $r.Close(); $z.Dispose()
$name = $m.Package.Identity.Name
if (-not (Get-AppxPackage -Name $name)) {
  Note 'install'
  $deps = @(Get-ChildItem "$Package\Dependencies\*" | ForEach-Object FullName)
  Add-AppxPackage -Path $main.FullName -DependencyPath $deps -ForceApplicationShutdown
}
$p = Get-AppxPackage -Name $name
if (-not $p) { throw 'not installed' }
Write-Host "installed $($p.PackageFullName), status $($p.Status)"
$data = "$env:LOCALAPPDATA\Packages\$($p.PackageFamilyName)"
New-Item -ItemType Directory -Force "$data\LocalState" | Out-Null
if ($Lines.Count) { [IO.File]::WriteAllLines("$data\LocalState\args.txt", $Lines) } elseif (Test-Path "$data\LocalState\args.txt") { Remove-Item "$data\LocalState\args.txt" }
$app = $m.Package.Applications.Application.Id
$exe = [IO.Path]::GetFileNameWithoutExtension($m.Package.Applications.Application.Executable)
if (Test-Path "$data\TempState\UnityPlayer.log") { Remove-Item "$data\TempState\UnityPlayer.log" }   # the run before must not answer for this one
# Every step starts like the first evening. This script ends the game the hard way, the game takes that for a crash, and after two of
# them it would start the next step in safe mode, with other pictures and another speed.
foreach ($d in "$data\LocalState", "$data\AC\Temp\CriticalMass") {
  foreach ($f in 'session.running', 'session.flag', 'session-history.txt') { if (Test-Path "$d\$f") { Remove-Item "$d\$f" } }
}
Note "start $app"
Start-Process explorer.exe "shell:AppsFolder\$($p.PackageFamilyName)!$app"
$log = "$data\TempState\UnityPlayer.log"
$start = Get-Date; $seen = $false; $peak = 0; $state = 'time is up'; $pressed = 0
while (((Get-Date) - $start).TotalSeconds -lt $Seconds) {
  Start-Sleep 2
  $proc = Get-Process $exe -ErrorAction SilentlyContinue
  if ($proc) { $seen = $true; $peak = [math]::Max($peak, $proc.PeakWorkingSet64) }
  if ($seen -and -not $proc) { $state = 'the app ended'; break }
  if ($proc -and $Away) {
    try { . "$PSScriptRoot\away.ps1" } catch { Add-Content "$Out\away.txt" "NOT RIGHT: the test itself broke: $_"; Write-Host "the test itself broke: $_ $($_.ScriptStackTrace)" }
    $state = 'the away test is over'; break
  }
  if ($proc -and $pressed -lt $Keys.Count -and ((Get-Date) - $start).TotalSeconds -ge ($pressed + 1) * $KeyEvery) {
    Save-Screen "$Out\key-$($pressed + 1).png"
    [Windows.Forms.SendKeys]::SendWait($Keys[$pressed]); Write-Host "pressed $($Keys[$pressed])"; $pressed++
  }
}
Write-Host "started: $seen; $state after $([int]((Get-Date) - $start).TotalSeconds) s; most memory $([math]::Round($peak / 1MB)) MB"
Note 'end, pictures and files'
Save-Screen "$Out\screen.png"
Get-Process $exe -ErrorAction SilentlyContinue | Stop-Process -Force
Get-ChildItem $data -Recurse -File | ForEach-Object { Write-Host "  $($_.FullName.Substring($data.Length)) $($_.Length)" }
Copy-GameFiles $data $Out
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Level = 1, 2; StartTime = $start } -ErrorAction SilentlyContinue | Select-Object -First 8 | ForEach-Object { $e = "event: $($_.ProviderName) $($_.Message -replace '\s+', ' ')"; Write-Host $e.Substring(0, [math]::Min(600, $e.Length)) }
Get-WinEvent -FilterHashtable @{ LogName = 'Microsoft-Windows-TWinUI/Operational'; Level = 1, 2; StartTime = $start } -ErrorAction SilentlyContinue | Select-Object -First 5 | ForEach-Object { Write-Host "activation: $($_.Message)" }
$text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
if ($text) { Write-Host '--- player log'; ($text -split "`n") | Select-Object -First 150 | ForEach-Object { Write-Host $_ } }
if (-not $KeepInstalled) { Remove-AppxPackage $p.PackageFullName }
if (-not $seen) { Write-Host 'NOT STARTED'; exit 2 }
if ($text -notmatch $Done) {
  if ($state -eq 'time is up') { Write-Host "TOO SLOW OR STUCK: still running after $Seconds s without '$Done'; screen.png shows how far it was"; exit 4 }
  Write-Host "ENDED EARLY: the log never said '$Done'"; exit 3
}
exit 0
