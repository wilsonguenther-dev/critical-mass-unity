# Blocks the game's own program file in Windows Firewall, out and in, and proves the block with a tool that stands in the game's place:
# Windows' curl.exe, copied to the very path the rule names, reaches a page before the rule and none after it, while curl.exe from its own
# place still does. Then the game comes back to that path; its checksum says it is the same file.
# Writes network.txt. Exit code 0 only when every line of the proof holds.
param([Parameter(Mandatory)][string]$Player, [Parameter(Mandatory)][string]$Out, [string]$Page = "https://example.com/")
$ErrorActionPreference = "Stop"
$game = (Resolve-Path (Join-Path $Player "CriticalMass.exe")).Path
$aside = Join-Path $Player "CriticalMass.exe.aside"
$curl = Join-Path $env:SystemRoot "System32\curl.exe"
$report = Join-Path $Out "network.txt"
$bad = 0
function Say($s) { Write-Host $s; Add-Content -Path $report -Value $s }
function Reach($exe) {   # "200", or why not
  $ErrorActionPreference = "Continue"
  $got = & $exe --silent --show-error --max-time 15 --output NUL --write-out "%{http_code}" $Page 2>$null
  $code = $LASTEXITCODE
  if ($code -eq 0) { return "page $got" } else { return "no page (curl code $code)" }
}
function Want($what, $got, $reach) {
  $ok = ($got -like "page 2*") -eq $reach
  if (-not $ok) { $script:bad++ }
  Say ("{0,-4} {1}: {2}" -f $(if ($ok) { "OK" } else { "BAD" }), $what, $got)
}
Say "Firewall profiles as found: $((Get-NetFirewallProfile | ForEach-Object { "$($_.Name) $($_.Enabled)" }) -join ', ')"
Set-NetFirewallProfile -Profile Domain, Private, Public -Enabled True
Say "Firewall profiles now: $((Get-NetFirewallProfile | ForEach-Object { "$($_.Name) $($_.Enabled)" }) -join ', ')"

$before = (Get-FileHash $game -Algorithm SHA256).Hash
Move-Item $game $aside
try {
  Copy-Item $curl $game
  Want "a network tool in the game's place, before the rule" (Reach $game) $true
  $programs = @($game)
  Get-ChildItem $Player -Filter *.exe | Where-Object { $_.FullName -ne $game } | ForEach-Object { $programs += $_.FullName }
  foreach ($p in $programs) {
    foreach ($way in "Outbound", "Inbound") {
      New-NetFirewallRule -DisplayName "proof $way $(Split-Path $p -Leaf)" -Program $p -Direction $way -Action Block -Profile Any -Enabled True | Out-Null
    }
  }
  Start-Sleep -Seconds 2
  Want "the same tool in the game's place, with the rule" (Reach $game) $false
  Want "the tool in its own place (this machine is online)" (Reach $curl) $true
}
finally {
  if (Test-Path $game) { Remove-Item -LiteralPath $game }
  Move-Item $aside $game
}
$after = (Get-FileHash $game -Algorithm SHA256).Hash
if ($after -ne $before) { $bad++ }
Say ("{0,-4} the game is back in its place, the same file ({1})" -f $(if ($after -eq $before) { "OK" } else { "BAD" }), $after.Substring(0, 16))
Get-NetFirewallRule -DisplayName "proof *" | ForEach-Object {
  Say ("     rule: {0}, {1}, {2}, enabled {3}, {4}" -f $_.DisplayName, $_.Direction, $_.Action, $_.Enabled, (Split-Path ($_ | Get-NetFirewallApplicationFilter).Program -Leaf))
}
if ($bad -gt 0) { Write-Host "::error::the network block is not proven ($bad lines are bad)"; exit 1 }
exit 0
