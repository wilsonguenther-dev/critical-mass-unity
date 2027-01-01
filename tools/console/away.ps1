# Run by try.ps1 (-Away) inside its own scope while the game is open: $p, $m, $exe, $log, $data and $Out come from there.
# It goes into a match by Enter, as a player would, and then, with $Away:
#   sleep  the window is minimised, so Windows puts the game to sleep in the middle of the match; it is woken, put to sleep again and
#          ended there, as a console may do. If Windows lets a minimised game run on, the debugger's order is tried (life.ps1)
#   pad    a make-believe controller is plugged in, used, pulled out and plugged in again (pad.ps1)
# away.txt gets one line per thing looked at, at once: RIGHT, NOT RIGHT, or NOT SHOWN when this machine could not do it.
function Say([string]$How, [string]$What) { Add-Content "$Out\away.txt" "${How}: $What"; Note "$How  $What" }
function Check([bool]$Ok, [string]$What) { if ($Ok) { Say 'RIGHT' $What } else { Say 'NOT RIGHT' $What } }
function Log-Text { if (Test-Path $log) { [string](Get-Content $log -Raw) } else { '' } }
function Log-Since([int]$At) { $t = Log-Text; if ($t.Length -gt $At) { $t.Substring($At) } else { '' } }
function Wait-Log([string]$Pattern, [int]$Seconds, [int]$After = 0) {
  $until = (Get-Date).AddSeconds($Seconds)
  do { if ((Log-Since $After) -match $Pattern) { return $true }; Start-Sleep 1 } while ((Get-Date) -lt $until)
  return $false
}
function Game { Get-Process $exe -ErrorAction SilentlyContinue | Select-Object -First 1 }
# The game's own "I am running" file: the data folder, or the temp folder it used up to the fourth build.
function Running-Mark { foreach ($d in "$data\LocalState", "$data\AC\Temp\CriticalMass") { if (Test-Path "$d\session.running") { return $true } }; return $false }

$inMatch = $false
foreach ($n in 1..6) {
  if ($inMatch = Wait-Log '\[CM\.Match\] seed' 12) { break }
  Note "Enter ($n)"
  [Windows.Forms.SendKeys]::SendWait('{ENTER}')
}
Check $inMatch 'Enter leads into a match'
if (-not $inMatch) { Save-Screen "$Out\no-match.png"; return }
Start-Sleep 22   # past the loading picture and the first words
Save-Screen "$Out\in-match.png"

if ($Away -eq 'sleep') {
  Note 'the window helper'
  Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Win {
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string kind, string title);
  [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr window, int how);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
}
'@
  # Asleep = every thread of the process is suspended; asked of Windows, not of the game.
  function Asleep { $q = Game; if (-not $q) { return $false }; return -not ($q.Threads | Where-Object { $_.ThreadState -ne 'Wait' -or $_.WaitReason -ne 'Suspended' }) }
  function Threads-Now { $q = Game; if ($q) { ($q.Threads | Group-Object { if ($_.ThreadState -eq 'Wait') { "$($_.WaitReason)" } else { "$($_.ThreadState)" } } | ForEach-Object { "$($_.Count) $($_.Name)" }) -join ', ' } else { 'no process' } }
  function Wait-Asleep([int]$Seconds) { foreach ($n in 1..$Seconds) { if (Asleep) { return $true }; if (-not (Game)) { return $false }; Start-Sleep 1 }; return $false }
  $full = $p.PackageFullName
  $window = [Win]::FindWindow('ApplicationFrameWindow', 'Critical Mass')
  Note "window $window"
  $life = $null
  function To-Sleep {
    Note 'minimise: Windows should put the game to sleep'
    [void][Win]::ShowWindowAsync($window, 6)
    if (Wait-Asleep 40) { return 'minimised' }
    if (-not (Game)) { return 'gone' }
    Note "still awake after 40 s (threads: $(Threads-Now)); the debugger's order instead"
    $script:life = Start-Helper 'life.ps1'
    if ((Ask $script:life '' 30) -ne 'ready' -or (Ask $script:life "hold $full") -ne 'done') { return '' }
    [void](Ask $script:life "sleep $full")
    if (Wait-Asleep 8) { return 'ordered' }
    return ''
  }
  $id = (Game).Id
  $at = (Log-Text).Length
  $how = To-Sleep
  Note "threads: $(Threads-Now); the game said it goes to sleep: $((Log-Since $at) -match '\[CM\.System\] asleep')"
  Save-Screen "$Out\asleep.png"
  if ($how -eq 'gone') { Say 'NOT RIGHT' 'the game ended when Windows told it to sleep'; return }
  if (-not $how) {
    if ((Log-Since $at) -match '\[CM\.System\] asleep') { Say 'NOT RIGHT' 'told to sleep, the game heard it and never lay still' }
    else { Say 'NOT SHOWN' 'neither minimising nor the order put the game to sleep on this machine' }
    Check ((Log-Since $at) -match 'during a match: paused') 'out of sight, the match waits behind the pause menu'
    return
  }
  Say 'RIGHT' "Windows put the game to sleep in the middle of the match ($how)"
  Check (-not (Running-Mark)) 'asleep, it left no sign of a crash'
  Start-Sleep 30
  $q = Game
  Check ($q -and $q.Id -eq $id) 'it lived through 30 seconds of sleep'
  Note 'wake'
  if ($how -eq 'ordered') { [void](Ask $life "wake $full") }
  [void][Win]::ShowWindowAsync($window, 9); [void][Win]::SetForegroundWindow($window)
  Check (Wait-Log '\[CM\.System\] awake again' 40 $at) 'it woke up'
  Check ((Log-Since $at) -match 'during a match: paused') 'the match waits behind the pause menu'
  Start-Sleep 8
  Save-Screen "$Out\awake.png"
  Check (Running-Mark) 'awake, it counts as running again'
  Note 'Enter on the pause menu'
  [Windows.Forms.SendKeys]::SendWait('{ENTER}')
  Start-Sleep 12
  Save-Screen "$Out\awake-and-on.png"
  $q = Game
  Check ($q -and $q.Id -eq $id) 'after Enter on the pause menu it runs on'
  Check ((Log-Since $at) -notmatch '(?m)^\w*Exception|device (removed|lost)|a real hang') 'no error in the log since the sleep'
  if ($q) {
    if ($how -eq 'ordered') { [void](Ask $life "sleep $full"); $again = Wait-Asleep 8 } else { $again = (To-Sleep) -in 'minimised', 'ordered' }
    if ($again) {
      Note 'end it while it sleeps'
      Game | Stop-Process -Force; Start-Sleep 3
      Check (-not (Game) -and -not (Running-Mark)) 'ended while asleep, it left no sign of a crash'
    } else { Say 'NOT SHOWN' 'the second sleep, to end the game in it' }
  }
  if ($life -and -not $life.HasExited) { [void](Ask $life "release $full"); [void](Ask $life 'quit' 5); if (-not $life.HasExited) { $life.Kill() } }
}

if ($Away -eq 'pad') {
  $pad = Start-Helper 'pad.ps1'
  try {
    $a = Ask $pad '' 30
    $at = (Log-Text).Length
    if ($a -eq 'ready') { $a = Ask $pad 'in' }
    if ($a -ne 'done') { Say 'NOT SHOWN' "no make-believe controller on this machine ($a)"; return }
    if (-not (Wait-Log '\[CM\.System\] controller Added' 20 $at)) { Say 'NOT SHOWN' 'Windows made the controller, the game never heard of it'; return }
    Say 'RIGHT' 'the game saw the controller come'
    [void](Ask $pad 'look 1')
    Save-Screen "$Out\pad-look.png"   # the prompts carry the controller's signs, the camera has turned
    [void](Ask $pad 'press A')
    Save-Screen "$Out\pad-a.png"
    $at = (Log-Text).Length
    if ((Ask $pad 'out') -ne 'done') { Say 'NOT SHOWN' 'the controller could not be pulled out'; return }
    Check (Wait-Log 'controller disconnected during a match: paused' 20 $at) 'controller out: the match is paused'
    Start-Sleep 4
    Save-Screen "$Out\pad-out.png"
    $at = (Log-Text).Length
    if ((Ask $pad 'in') -ne 'done') { Say 'NOT SHOWN' 'the controller could not be plugged in again'; return }
    Check (Wait-Log 'controller reconnected: resumed' 20 $at) 'controller in again: the match goes on'
    Start-Sleep 4
    Save-Screen "$Out\pad-in-again.png"
  } finally {
    if (-not $pad.HasExited) { [void](Ask $pad 'quit' 5) }
    if (-not $pad.HasExited) { $pad.Kill() }
  }
}
