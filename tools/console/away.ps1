# Run by try.ps1 (-Away) inside its own scope while the game is open: $exe, $log and $Out come from there. It goes into a match by
# Enter, as a player would, minimises the window, brings it back and goes on. away.txt gets one line per thing looked at, at once.
# Real sleep and a make-believe controller were tried here on 2027-01-01 (run 53111138724) and GitHub's machine can do neither: it
# lets a minimised game run on, the debugger's order to sleep never comes back, and the class that makes a controller is not there.
function Check([bool]$Ok, [string]$What) { $line = "$(if ($Ok) { 'RIGHT' } else { 'NOT RIGHT' }): $What"; Add-Content "$Out\away.txt" $line; Note $line }
function Log-Text { if (Test-Path $log) { [string](Get-Content $log -Raw) } else { '' } }
function Log-Since([int]$At) { $t = Log-Text; if ($t.Length -gt $At) { $t.Substring($At) } else { '' } }
function Wait-Log([string]$Pattern, [int]$Seconds, [int]$After = 0) {
  $until = (Get-Date).AddSeconds($Seconds)
  do { if ((Log-Since $After) -match $Pattern) { return $true }; Start-Sleep 1 } while ((Get-Date) -lt $until)
  return $false
}
function Game { Get-Process $exe -ErrorAction SilentlyContinue | Select-Object -First 1 }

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

Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Win {
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string kind, string title);
  [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr window, int how);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
}
'@
$window = [Win]::FindWindow('ApplicationFrameWindow', 'Critical Mass')
$id = (Game).Id
$at = (Log-Text).Length
Note "minimise window $window"
[void][Win]::ShowWindowAsync($window, 6)
Check (Wait-Log 'during a match: paused' 20 $at) 'out of sight, the match waits behind the pause menu'
Start-Sleep 5
Note 'bring it back'
[void][Win]::ShowWindowAsync($window, 9); [void][Win]::SetForegroundWindow($window)
Start-Sleep 5
Save-Screen "$Out\back.png"   # the pause menu
Note 'Enter on the pause menu'
[Windows.Forms.SendKeys]::SendWait('{ENTER}')
Start-Sleep 12
Save-Screen "$Out\back-and-on.png"   # no menu, and the clock has moved
$q = Game
Check ($q -and $q.Id -eq $id) 'brought back, it runs on after Enter'
Check ((Log-Since $at) -notmatch '(?m)^\w*Exception|device (removed|lost)|a real hang') 'no error in the log since then'
