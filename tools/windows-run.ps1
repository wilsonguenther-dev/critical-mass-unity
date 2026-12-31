# DG-56: the Windows test run. Put this file next to CriticalMass.exe (the Windows zip ships it) and run, in PowerShell:
#   powershell -ExecutionPolicy Bypass -File .\windows-run.ps1
# Pass A (logic): -batchmode -nographics autoplay match; Pass B (graphics): a real Direct3D 11 window at 1280x720 for one
# autoplay match with screenshots at the title and mid-match. Uses its own data folder (never your settings). At the end
# it prints PASS or FAIL per pass and leaves CriticalMass-windows-test-<time>.zip on your Desktop: send that zip back.
# Exit code: 0 when both passes pass. Optional: -Quick (Pass B only, 4x speed), -SkipB (Pass A only, the CI logic run),
# -Trace (Pass B also records the Direct3D 11 shader warm-up states to test-<time>\data-b\traces, ShaderWarmup / DG-59),
# A pass also FAILS when the game froze: any frame over 250 ms after its first 10 seconds (loading left out).
# -PlantFreeze (test of that check only: the game sleeps 1 second once in pass B, so pass B must FAIL),
# -Demo (the demo player: every log must say the demo build is on, and Pass S plays one sandbox match, no window).
param([switch]$Quick, [switch]$SkipB, [switch]$Trace, [switch]$Demo, [switch]$PlantFreeze, [string]$Exe = ".\CriticalMass.exe")
$ErrorActionPreference = "Stop"
if (-not (Test-Path $Exe)) { Write-Host "CriticalMass.exe is not in this folder. Run this from the unzipped game folder."; exit 66 }
$stamp = (Get-Date).ToUniversalTime().ToString("yyyyMMdd-HHmmss")
$out = Join-Path (Get-Location) "test-$stamp"
New-Item -ItemType Directory -Force -Path $out | Out-Null
function Check-Log($log, $needDevice) {
  if (-not (Test-Path $log)) { return "no log" }
  $t = Get-Content $log -Raw
  $why = @()
  if ($t -notmatch "\[CM\.Autoplay\] MATCH END") { $why += "no MATCH END" }
  $exc = ([regex]::Matches($t, "(?m)^\s*(?:[\w.]+\.)?\w*Exception\b")).Count
  if ($exc -gt 0) { $why += "$exc exception lines" }
  # our own frame-time line names engine phases, one of them "PostLateUpdate.ShaderHandleErrors": that line only is left out
  if (($t -creplace "(?m)^\[CM\.Frames\].*$", "") -match "(?i)shader.*error|error.*shader") { $why += "shader errors" }
  if ($needDevice -and $t -notmatch "Direct3D 11") { $why += "no Direct3D 11 line" }
  if ($Demo -and $t -notmatch "\[CriticalMass\] demo build: on") { $why += "not a demo build" }
  if ($why.Count -eq 0) { return "ok" } else { return ($why -join ", ") }
}
# Every frame of the match is a row of frames-X.csv. "" = no freeze; else the worst frame, when it was, and the part of the game that took longest.
function Check-Freezes($csv, $log) {
  $limitMs = 250; $skipSeconds = 10
  if (-not (Test-Path $csv)) { return "no frame times" }
  $inv = [Globalization.CultureInfo]::InvariantCulture
  $names = $null; $at = 0.0; $played = 0; $slow = 0; $worst = 0.0; $where = ""
  foreach ($line in [IO.File]::ReadAllLines((Resolve-Path $csv).ProviderPath)) {
    if ($line.Length -eq 0 -or $line[0] -eq '#') { continue }
    $c = $line.Split(',')
    if ($null -eq $names) {
      $names = $c
      $iMs = [Array]::IndexOf($names, 'frame_ms'); $iLoad = [Array]::IndexOf($names, 'loading')
      if ($iMs -lt 0 -or $iLoad -lt 0) { return "frame times without frame_ms or loading" }
      continue
    }
    $ms = [double]::Parse($c[$iMs], $inv)
    $at += $ms / 1000
    if ($c[$iLoad] -ne '0' -or $at -lt $skipSeconds) { continue }
    $played++
    if ($ms -le $limitMs) { continue }
    $slow++
    if ($ms -le $worst) { continue }
    $worst = $ms; $part = ""; $partMs = -1.0
    for ($i = 0; $i -lt $names.Length -and $i -lt $c.Length; $i++) {
      if (-not $names[$i].StartsWith('slot_')) { continue }
      $v = [double]::Parse($c[$i], $inv)
      if ($v -gt $partMs) { $partMs = $v; $part = $names[$i] }
    }
    $where = [string]::Format($inv, "{0:0} ms in frame {1}, {2:0.0} s in, longest part {3} {4:0} ms", $ms, $c[0], $at, $part, $partMs)
  }
  if ($played -eq 0) { return "no frame times after the first $skipSeconds s" }
  if (Test-Path $log) { Select-String -Path $log -SimpleMatch "[CM.Freeze]" | ForEach-Object { Write-Host ("  " + $_.Line) } }
  if ($slow -eq 0) { return "" }
  if ($env:GITHUB_ACTIONS -eq "true") { Write-Host "::error::The game froze: $where" }
  return "$slow freezes over $limitMs ms (worst: $where)"
}
function Add-Freezes($result, $csv, $log) {
  $f = Check-Freezes $csv $log
  if ($f -eq "") { return $result }
  if ($result -eq "ok") { return $f }
  return "$result, $f"
}
$results = @{}
$codes = @{}
if (-not $Quick) {
  Write-Host "Pass A: the game logic, no window (about 4 minutes)..."
  $a = Start-Process $Exe -ArgumentList '-batchmode','-nographics','-autoplay','-quitAfterMatch','-autoplaySpeed','8','-dataDir',"$out\data-a",'-logFile',"$out\Player-A.log",'-perfLog',"$out\perf-A.json" -Wait -PassThru
  $codes.A = $a.ExitCode
  $results.A = Check-Log "$out\Player-A.log" $false
  $results.A = Add-Freezes $results.A "$out\frames-A.csv" "$out\Player-A.log"
  Write-Host ("Pass A: exit {0}, {1}" -f $a.ExitCode, $results.A)
}
if ($Demo -and -not $Quick) {
  # -sandbox makes autoplay's match a sandbox match; its end logs "[CM.Autoplay] SANDBOX ok" only when the demo rules were
  # really on. A player that does not know -sandbox plays the normal match, so the missing line is a FAIL, never a quiet pass.
  Write-Host "Pass S: one sandbox match, no window (about 4 minutes, at most 25)..."
  $s = Start-Process $Exe -ArgumentList '-batchmode','-nographics','-sandbox','-autoplay','-quitAfterMatch','-autoplaySpeed','8','-autoplayTimeout','1500','-dataDir',"$out\data-s",'-logFile',"$out\Player-S.log",'-perfLog',"$out\perf-S.json" -Wait -PassThru
  $codes.S = $s.ExitCode
  $results.S = Check-Log "$out\Player-S.log" $false
  if (-not (Test-Path "$out\Player-S.log") -or -not (Select-String -Path "$out\Player-S.log" -SimpleMatch "[CM.Autoplay] SANDBOX ok" -Quiet)) {
    $results.S = "no SANDBOX ok line; " + $results.S
  }
  $results.S = Add-Freezes $results.S "$out\frames-S.csv" "$out\Player-S.log"
  Write-Host ("Pass S: exit {0}, {1}" -f $s.ExitCode, $results.S)
}
if (-not $SkipB) {
  $speed = if ($Quick) { '4' } else { '2' }
  Write-Host "Pass B: a real game window for one match (leave it alone; about 4 to 8 minutes)..."
  $argsB = @('-force-d3d11','-screen-fullscreen','0','-screen-width','1280','-screen-height','720','-autoplay','-quitAfterMatch','-autoplaySpeed',$speed,'-shots','-dataDir',"$out\data-b",'-logFile',"$out\Player-B.log",'-perfLog',"$out\perf-B.json")
  if ($Trace) { $argsB += '-traceStates' }
  if ($PlantFreeze) { $argsB += '-debugHangSeconds','1','-debugHangAfter','25' }
  $b = Start-Process $Exe -ArgumentList $argsB -Wait -PassThru
  $codes.B = $b.ExitCode
  $results.B = Check-Log "$out\Player-B.log" $true
  $results.B = Add-Freezes $results.B "$out\frames-B.csv" "$out\Player-B.log"
  foreach ($s in 'shot-title.png','shot-mid.png') { if (-not (Test-Path "$out\data-b\$s")) { $results.B += ", missing $s" } }
  Write-Host ("Pass B: exit {0}, {1}" -f $b.ExitCode, $results.B)
}
# System facts for us (no personal data: Windows version, CPU, GPU, memory, displays).
Get-CimInstance Win32_OperatingSystem | Select-Object Caption, Version | Out-File "$out\system.txt"
Get-CimInstance Win32_Processor | Select-Object Name, NumberOfCores | Out-File -Append "$out\system.txt"
Get-CimInstance Win32_VideoController | Select-Object Name, DriverVersion, AdapterRAM, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate | Out-File -Append "$out\system.txt"
Get-CimInstance Win32_ComputerSystem | Select-Object TotalPhysicalMemory | Out-File -Append "$out\system.txt"
$zip = Join-Path ([Environment]::GetFolderPath("Desktop")) "CriticalMass-windows-test-$stamp.zip"
Compress-Archive -Path "$out\*" -DestinationPath $zip -Force
$pass = $true
foreach ($k in $results.Keys) { if ($results[$k] -ne "ok" -or $codes[$k] -ne 0) { $pass = $false } }
Write-Host ""
if ($pass) { Write-Host "PASS. Send this file back: $zip" } else { Write-Host "FAIL. Send this file back: $zip" }
if ($pass) { exit 0 } else { exit 1 }
