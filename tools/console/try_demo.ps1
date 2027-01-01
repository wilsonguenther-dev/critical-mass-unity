# The demo package on a clean Windows machine: (1) it opens with no arguments, as on the console, and
# Enter leads from the first page through the menu into a match; (2) one sandbox
# match plays itself to its end; (3) fixed-seed matches give the same result as the PC player (-Pc: its folder), number for number;
# (4) in a match a player started, the game is put to sleep, woken, and ended asleep, and a controller comes, goes and comes back.
param([Parameter(Mandatory)][string]$Package, [Parameter(Mandatory)][string]$Out, [string]$Pc = '', [int[]]$Seeds = @(1337, 1, 2, 3))
$bad = @(); $unshown = @()
$try = "$PSScriptRoot\try.ps1"
Write-Host '=== 1. the menu'
& $try -Package $Package -Out "$Out\menu" -Done '\[CM\.Governor\] quality=Low' -Seconds 170 -Keys (@('{ENTER}') * 10) -KeyEvery 15 -KeepInstalled
if ($LASTEXITCODE) { $bad += "menu ($LASTEXITCODE)" }
Write-Host '=== 2. one match'
& $try -Package $Package -Out "$Out\match" -Lines '-sandbox', '-autoplay', '-quitAfterMatch', '-autoplaySpeed', '8', '-autoplayTimeout', '1500', '-shots' -Done '\[CM\.Autoplay\] MATCH END' -Seconds 1700 -KeepInstalled
if ($LASTEXITCODE) { $bad += "match ($LASTEXITCODE)" }
Write-Host '=== 2b. the same on the fallback graphics the console has (Direct3D 11, feature level 10.1)'
& $try -Package $Package -Out "$Out\match-d3d11-10-1" -Lines '-force-d3d11', '-force-feature-level-10-1', '-sandbox', '-autoplay', '-quitAfterMatch', '-autoplaySpeed', '8', '-shots' -Done 'api=Direct3D11' -Seconds 300 -KeepInstalled
if ($LASTEXITCODE) { $bad += "fallback graphics ($LASTEXITCODE)" }
Write-Host '=== 3. fixed seeds'
$state = "$env:LOCALAPPDATA\Packages\$((Get-AppxPackage -Name CriticalMassDemo).PackageFamilyName)\LocalState"
foreach ($seed in $Seeds) {
  & $try -Package $Package -Out "$Out\seed-$seed" -Lines '-seed', "$seed", '-simHashOut', "$state\hash-$seed.txt" -Done 'SIMHASH seed' -Seconds 900 -KeepInstalled | Out-Null
  $a = if (Test-Path "$state\hash-$seed.txt") { (Get-Content "$state\hash-$seed.txt" -Raw).Trim() } else { 'no result' }
  Write-Host "console player: $a"
  if ($Pc) {
    Push-Location $Pc
    Start-Process .\CriticalMass.exe -ArgumentList '-batchmode', '-nographics', '-seed', "$seed", '-simHashOut', "$Pc\hash-$seed.txt", '-dataDir', "$Pc\data", '-logFile', "$Pc\seed-$seed.log" -Wait
    Pop-Location
    $b = if (Test-Path "$Pc\hash-$seed.txt") { (Get-Content "$Pc\hash-$seed.txt" -Raw).Trim() } else { 'no result' }
    Write-Host "PC player:      $b  -> $(if ($a -eq $b -and $a -ne 'no result') { 'THE SAME' } else { 'DIFFERENT' })"
    if ($a -ne $b) { $bad += "seed $seed" }
  }
}
foreach ($away in 'sleep', 'pad') {
  Write-Host "=== 4. away: $away"
  & $try -Package $Package -Out "$Out\$away" -Away $away -Done '\[CM\.Match\] seed' -Seconds 600 -KeepInstalled
  if ($LASTEXITCODE) { $bad += "$away ($LASTEXITCODE)" }
  $found = if (Test-Path "$Out\$away\away.txt") { @(Get-Content "$Out\$away\away.txt") } else { @('NOT RIGHT: the away test never began') }
  $bad += @($found | Where-Object { $_ -like 'NOT RIGHT*' } | ForEach-Object { "$away $_" })
  $unshown += @($found | Where-Object { $_ -like 'NOT SHOWN*' })
}
if ($unshown) { Write-Host "this machine could not show: $($unshown -join '; ')" }
if ($bad) { Write-Host "NOT RIGHT: $($bad -join ', ')"; exit 1 }
Write-Host 'ALL RIGHT'
