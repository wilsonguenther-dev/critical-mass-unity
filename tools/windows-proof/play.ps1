# Plays tests 1 to 12 on the blocked Windows player and writes one table (results.tsv, results.md) and a picture of each test.
# A player that knows -proofTour plays them itself, by menu, key and mouse, and writes results.tsv (DemoTour.Proof). An older one plays
# -demoTour: that shows how far it goes on Windows, but the tour works the demo board from inside, so nothing there is a PASS.
# Exit code 0: every test was played and none failed.
param([Parameter(Mandatory)][string]$Player, [Parameter(Mandatory)][string]$Out, [int]$Minutes = 40, [string]$Size = "1024x576", [string]$Reach = "example.com:443")
$ErrorActionPreference = "Stop"
$game = (Resolve-Path (Join-Path $Player "CriticalMass.exe")).Path
$data = Join-Path $Out "data"
$log = Join-Path $Out "Player.log"
New-Item -ItemType Directory -Force -Path $data | Out-Null
$w, $h = $Size.Split('x')
$code = [IO.File]::ReadAllBytes((Join-Path $Player "CriticalMass_Data\Managed\CriticalMass.Runtime.dll"))
$driver = [Text.Encoding]::Latin1.GetString($code).Contains(("-prooftour".ToCharArray() -join "`0"))   # a text in the file: two bytes a letter
$flag = if ($driver) { @("-proofTour", "-proofReach", $Reach) } else { @("-demoTour") }
Write-Host "this build $(if ($driver) { 'has' } else { 'does NOT have' }) the driver for the tests; it plays $($flag[0])"

$line = @("-force-d3d11", "-screen-fullscreen", "0", "-screen-width", $w, "-screen-height", $h, "-tourSize", $Size, "-dataDir", "`"$data`"", "-logFile", "`"$log`"") + $flag
$child = Start-Process $game -ArgumentList $line -PassThru
$null = $child.Handle
$end = (Get-Date).AddMinutes($Minutes)
$seen = @{}; $looks = 0; $read = 0
while (-not $child.WaitForExit(5000)) {
  $looks++
  # every connection or open port the game has, loopback left out
  Get-NetTCPConnection -OwningProcess $child.Id -ErrorAction SilentlyContinue | Where-Object { $_.RemoteAddress -notin "127.0.0.1", "::1", "0.0.0.0", "::" -and $_.State -eq "Established" } |
    ForEach-Object { $seen["$($_.RemoteAddress):$($_.RemotePort)"] = 1 }
  if (Test-Path $log) {
    $lines = @(Get-Content $log -ErrorAction SilentlyContinue | Where-Object { $_ -match '^\[CM\.(DemoTour|Proof)\].*(REACHED|PASS|FAIL|LOOK|done|STOPPED)' })
    for (; $read -lt $lines.Count; $read++) { Write-Host ("{0:HH:mm:ss} {1}" -f (Get-Date), $lines[$read].Substring(0, [math]::Min(230, $lines[$read].Length))) }
  }
  if ((Get-Date) -gt $end) {
    Write-Host "::error::the game did not finish in $Minutes minutes"
    try {
      Add-Type -AssemblyName System.Windows.Forms, System.Drawing
      $b = [Windows.Forms.Screen]::PrimaryScreen.Bounds
      $shot = New-Object Drawing.Bitmap $b.Width, $b.Height
      [Drawing.Graphics]::FromImage($shot).CopyFromScreen($b.Location, [Drawing.Point]::Empty, $b.Size)
      $shot.Save((Join-Path $Out "stopped.png"))
    } catch { Write-Host "no picture of the screen: $_" }
    Stop-Process -Id $child.Id -Force
    $child.WaitForExit(10000) | Out-Null
    break
  }
}
$exit = $child.ExitCode
$net = "the game held $($seen.Count) connections to other machines in $looks looks, one every 5 seconds$(if ($seen.Count) { ': ' + ($seen.Keys -join ', ') })"
Add-Content (Join-Path $Out "network.txt") $net
Write-Host "game exit code $exit; $net"

$rows = @()
$tsv = Join-Path $data "results.tsv"
if (Test-Path $tsv) {
  foreach ($l in Get-Content $tsv -Encoding utf8) { $c = $l.Split("`t"); if ($c.Count -ge 4) { $rows += [pscustomobject]@{ Test = $c[0]; What = $c[1]; Result = $c[2]; Fact = $c[3] } } }
}
elseif (-not $driver) {
  $t = @(Get-Content $log | Where-Object { $_ -match '^\[CM\.DemoTour\] \d\d+-\S+ (REACHED|NOT REACHED)' })
  $map = [ordered]@{
    "1" = "a solo match from the main menu|^(main-menu|loading|match-start)$|match-start"
    "2" = "six classes in a running match|^switch-to-|switch-to-warrior"
    "3" = "an enemy of each class|^(one-enemy|all-six-enemies)$|all-six-enemies"
    "4" = "enemies frozen and awake|^bots-|bots-frozen"
    "5" = "health refilled|^(hurt|health-refilled)$|health-refilled"
    "6" = "any load, corruption up and down|^(biomass-\d+|corruption-.*|panel-with-biomass-200)$|panel-with-biomass-200"
    "7" = "slower with more food|^biomass-\d+$|biomass-200"
    "8" = "restart|^restarted$|restarted"
    "9" = "throw|^throw-|throw-hold-pile"
    "10" = "wind-up and follow-through|^attack-|attack-warrior"
    "11" = "the menus|^(main-menu|class-select-.*|pause|demo-controls)$|demo-controls"
    "12" = "the young kaiju|^young-kaiju$|young-kaiju"
  }
  foreach ($k in $map.Keys) {
    $part = $map[$k]; $what = $part.Substring(0, $part.IndexOf('|')); $picture = $part.Substring($part.LastIndexOf('|') + 1)
    $names = $part.Substring($what.Length + 1, $part.Length - $what.Length - $picture.Length - 2)
    $mine = @($t | ForEach-Object {
      $m = [regex]::Match($_, '^\[CM\.DemoTour\] \d\d+-(\S+) (REACHED|NOT REACHED)(.*)$')
      if ($m.Success -and [regex]::IsMatch($m.Groups[1].Value, $names)) { [pscustomobject]@{ Name = $m.Groups[1].Value; Ok = $m.Groups[2].Value -eq 'REACHED'; Rest = $m.Groups[3].Value } }
    })
    $missed = @($mine | Where-Object { -not $_.Ok })
    $fact = "the older tour reached $($mine.Count - $missed.Count) of $($mine.Count) steps$(if ($missed.Count) { '; missed: ' + (($missed | ForEach-Object { $_.Name + $_.Rest }) -join ' / ') })"
    $rows += [pscustomobject]@{ Test = $k; What = $what; Result = $(if ($mine.Count -eq 0) { "NOT PLAYED" } else { "LOOK" }); Fact = $fact }
    $file = Get-ChildItem $data -Filter "tour-*-$picture*.png" | Select-Object -First 1
    if ($file) { Copy-Item $file.FullName (Join-Path $data ("test-{0:00}.png" -f [int]$k)) }
  }
}
Get-ChildItem $data -Filter "test-*.png" | ForEach-Object { Copy-Item $_.FullName $Out }
$rows | ForEach-Object { "$($_.Test)`t$($_.What)`t$($_.Result)`t$($_.Fact)" } | Set-Content (Join-Path $Out "results.tsv") -Encoding utf8
$md = @("# Tests 1 to 12 on Windows", "", (Get-Content (Join-Path $Out "build.txt") -ErrorAction SilentlyContinue), "", "| Test | What | Result | Measured |", "|---|---|---|---|")
foreach ($r in $rows) { $md += "| $($r.Test) | $($r.What) | $($r.Result) | $($r.Fact.Replace('|', '/')) |" }
$md += @("", "PASS and FAIL are measured. LOOK means that only an eye can judge the picture.", "", "## The network", "", '```') + (Get-Content (Join-Path $Out "network.txt")) + @('```')
$md | Set-Content (Join-Path $Out "results.md") -Encoding utf8
if ($env:GITHUB_STEP_SUMMARY) { $md | Add-Content $env:GITHUB_STEP_SUMMARY -Encoding utf8 }
$rows | Format-Table Test, Result, Fact -Wrap | Out-String -Width 220 | Write-Host
$tests = @($rows | ForEach-Object { $_.Test -replace '\D', '' } | Sort-Object -Unique)
$failed = @($rows | Where-Object { $_.Result -in "FAIL", "NOT PLAYED" })
if (-not $driver) { Write-Host "::warning::this build has no driver for the tests: pictures only, no PASS"; if ($exit -ne 0) { exit 1 } else { exit 0 } }
if ($exit -ne 0 -or $seen.Count -gt 0 -or $tests.Count -lt 12 -or $failed.Count -gt 0) { Write-Host "::error::exit code $exit, $($tests.Count) of 12 tests, $($failed.Count) lines failed"; exit 1 }
Write-Host "every test was played and none failed"
exit 0
