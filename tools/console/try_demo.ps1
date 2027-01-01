# The demo package on a clean Windows machine. Every step is a process of its own with its own limit; one that hangs is ended, with a
# line that says where it stood, a picture (hung.png) and the game's log, and the next one begins. All of it ends within -Minutes;
# what no longer fits is named.
#   menu         it opens with no arguments, as on the console, and Enter leads from the first page into a match
#   away         in such a match the window is minimised and brought back (away.ps1)
#   seeds        fixed-seed matches give the same result as the PC player (-Pc: its folder), number for number
#   match        one sandbox match plays itself to its end, with the lightest pictures: this machine draws without a graphics chip, two
#                to five pictures a second, and its speed differs by a third from day to day
#   match-d3d11-10-1   the same on the fallback graphics the console has (Direct3D 11, feature level 10.1), with the console's Low
param([Parameter(Mandatory)][string]$Package, [Parameter(Mandatory)][string]$Out, [string]$Pc = '', [int[]]$Seeds = @(1337, 1, 2, 3), [string]$Only = '', [double]$Minutes = 17.5)
$try = "$PSScriptRoot\try.ps1"
if ($Only) {
  $to = "$Out\$Only"
  $auto = '-sandbox', '-autoplay', '-quitAfterMatch', '-autoplaySpeed', '8', '-autoplayTimeout', '1500', '-shots'
  switch ($Only) {
    'menu' { & $try -Package $Package -Out $to -Done '\[CM\.Match\] seed' -Seconds 90 -Keys (@('{ENTER}') * 5) -KeyEvery 15 -KeepInstalled; exit $LASTEXITCODE }
    'away' { & $try -Package $Package -Out $to -Away -Done '\[CM\.Match\] seed' -Seconds 300 -KeepInstalled; exit $LASTEXITCODE }
    'match' { & $try -Package $Package -Out $to -Lines ($auto + '-quality', 'verylow') -Done '\[CM\.Autoplay\] MATCH END' -Seconds 600 -KeepInstalled; exit $LASTEXITCODE }
    'match-d3d11-10-1' { & $try -Package $Package -Out $to -Lines (@('-force-d3d11', '-force-feature-level-10-1', '-quality', 'low') + $auto) -Done '(?s)api=Direct3D11.*MATCH END' -Seconds 240 -KeepInstalled; exit $LASTEXITCODE }
    'seeds' {
      $bad = 0
      $state = "$((Get-ChildItem "$env:LOCALAPPDATA\Packages" -Directory -Filter 'CriticalMassDemo_*' | Select-Object -First 1).FullName)\LocalState"
      foreach ($seed in $Seeds) {
        & $try -Package $Package -Out "$to\$seed" -Lines '-seed', "$seed", '-simHashOut', "$state\hash-$seed.txt" -Done 'SIMHASH seed' -Seconds 40 -KeepInstalled | Out-Null
        $a = if (Test-Path "$state\hash-$seed.txt") { (Get-Content "$state\hash-$seed.txt" -Raw).Trim() } else { 'no result' }
        Write-Host "console player: $a"
        if (-not $Pc) { if ($a -eq 'no result') { $bad++ }; continue }
        $pcRun = Start-Process "$Pc\CriticalMass.exe" -WorkingDirectory $Pc -PassThru -ArgumentList '-batchmode', '-nographics', '-seed', "$seed", '-simHashOut', "$Pc\hash-$seed.txt", '-dataDir', "$Pc\data", '-logFile', "$Pc\seed-$seed.log"
        if (-not $pcRun.WaitForExit(40000)) { Write-Host 'the PC player did not end in 40 s'; $pcRun.Kill() }
        $b = if (Test-Path "$Pc\hash-$seed.txt") { (Get-Content "$Pc\hash-$seed.txt" -Raw).Trim() } else { 'no result' }
        Write-Host "PC player:      $b  -> $(if ($a -eq $b -and $a -ne 'no result') { 'THE SAME' } else { 'DIFFERENT' })"
        if ($a -ne $b -or $a -eq 'no result') { $bad++ }
      }
      exit $bad
    }
    default { Write-Host "no step called $Only"; exit 9 }
  }
}

$end = (Get-Date).AddMinutes($Minutes)
$all = $Out
New-Item -ItemType Directory -Force $all | Out-Null
. "$PSScriptRoot\common.ps1"
$limits = [ordered]@{ 'menu' = 150; 'away' = 200; 'seeds' = 150; 'match' = 630; 'match-d3d11-10-1' = 270 }
$bad = @(); $unshown = @(); $table = @()
foreach ($name in $limits.Keys) {
  $left = [int]($end - (Get-Date)).TotalSeconds
  if ($left -lt 45) { $unshown += "$name (no time left)"; $table += "$name`: NOT RUN, no time left"; continue }
  $limit = [math]::Min($limits[$name], $left)
  Write-Host "=== $name (at most $limit s)"
  $Out = "$all\$name"   # where Note writes
  New-Item -ItemType Directory -Force $Out | Out-Null
  $line = '-NoProfile', '-File', "`"$PSCommandPath`"", '-Package', "`"$Package`"", '-Out', "`"$all`"", '-Only', $name
  if ($Pc) { $line += '-Pc', "`"$Pc`"" }
  $began = Get-Date
  $child = Start-Process (Get-Process -Id $PID).Path -ArgumentList $line -NoNewWindow -PassThru
  $null = $child.Handle   # without it the exit code is lost
  if ($child.WaitForExit($limit * 1000)) {
    $code = $child.ExitCode
    $why = if ($name -eq 'seeds') { "$code seeds differ or gave no result" } else { switch ($code) { 2 { 'it never started' } 3 { 'the game ended too early' } 4 { 'too slow or stuck, see screen.png' } default { "code $code" } } }
    $how = if ($code) { "NOT RIGHT: $why" } else { 'done' }
    if ($code) { $bad += "$name ($why)" }
  } else {
    $last = if (Test-Path "$Out\steps.txt") { Get-Content "$Out\steps.txt" -Tail 1 } else { 'nothing yet' }
    $how = if ($limit -lt $limits[$name]) { "CUT, the time for the whole test is up. It stood at: $last" } else { "HUNG, ended after $limit s. It stood at: $last" }
    Save-Screen "$Out\hung.png"
    $child.Kill($true)
    $games = @(Get-Process | Where-Object { $_.Path -like '*\WindowsApps\CriticalMass*' })
    foreach ($g in $games) { Write-Host "the game: $($g.ProcessName), $([math]::Round($g.WorkingSet64 / 1MB)) MB, answers: $($g.Responding)" }
    $games | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep 2
    $data = (Get-ChildItem "$env:LOCALAPPDATA\Packages" -Directory -Filter 'CriticalMassDemo_*' -ErrorAction SilentlyContinue | Select-Object -First 1).FullName
    if ($data) {
      Copy-GameFiles $data $Out
      if (Test-Path "$Out\TempState\UnityPlayer.log") { Write-Host '--- the end of the player log'; Get-Content "$Out\TempState\UnityPlayer.log" -Tail 60 | ForEach-Object { Write-Host $_ } }
    }
    if ($how -like 'CUT*') { $unshown += "$name (cut, no time left)" } else { $bad += "$name (hung)" }
  }
  $table += "$name`: $how ($([int]((Get-Date) - $began).TotalSeconds) s)"
  if (Test-Path "$Out\away.txt") {
    $found = @(Get-Content "$Out\away.txt")
    $table += @($found | ForEach-Object { "    $_" })
    $bad += @($found | Where-Object { $_ -like 'NOT RIGHT*' } | ForEach-Object { "$name $_" })
  }
}
Write-Host '=== what came of it'
$table | ForEach-Object { Write-Host $_ }
$table | Set-Content "$all\result.txt"
if ($env:GITHUB_STEP_SUMMARY) { '```', $table, '```' | ForEach-Object { $_ } | Add-Content $env:GITHUB_STEP_SUMMARY }
Write-Host 'only the real console can show: sleep and waking, a controller out and in, the B button, its speed'
if ($unshown) { Write-Host "not shown: $($unshown -join '; ')" }
if ($bad) { Write-Host "NOT RIGHT: $($bad -join ', ')"; exit 1 }
Write-Host 'ALL RIGHT, as far as it was shown'
exit 0
