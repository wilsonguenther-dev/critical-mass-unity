# Run by try.ps1 (-During) inside its own scope while the game is open: $p, $exe, $log, $data, $Out and Save-Screen come from there.
# It goes into a match by Enter, as a player would, and then, with $Away:
#   sleep  Windows puts the package to sleep in the middle of the match and wakes it; then it ends the game while it sleeps
#   pad    a make-believe controller is plugged in, used, pulled out and plugged in again
# $Results gets one line per thing looked at: RIGHT, NOT RIGHT, or NOT SHOWN when this machine could not do it.
function Say([string]$How, [string]$What) { $Results.Add("${How}: $What"); Write-Host "$How  $What" }
function Log-Text { if (Test-Path $log) { Get-Content $log -Raw } else { '' } }
function Wait-Log([string]$Pattern, [int]$Seconds, [int]$After = 0) {
  $until = (Get-Date).AddSeconds($Seconds)
  do {
    $t = Log-Text
    if ($t -and $t.Length -gt $After -and $t.Substring($After) -match $Pattern) { return $true }
    Start-Sleep 1
  } while ((Get-Date) -lt $until)
  return $false
}
function Check([bool]$Ok, [string]$What) { if ($Ok) { Say 'RIGHT' $What } else { Say 'NOT RIGHT' $What } }

$inMatch = $false
foreach ($n in 1..16) {
  if ($inMatch = Wait-Log '\[CM\.Match\] seed' 15) { break }
  [Windows.Forms.SendKeys]::SendWait('{ENTER}')
}
Check $inMatch 'Enter leads into a match'
if (-not $inMatch) { return }
Start-Sleep 30   # past the loading picture and the first words
Save-Screen "$Out\in-match.png"
$marker = "$data\LocalState\session.running"

if ($Away -eq 'sleep') {
  Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
[ComImport, Guid("F27C3930-8029-4AD1-94E3-3DBA417810C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IPackageDebugSettings {
  void EnableDebugging([MarshalAs(UnmanagedType.LPWStr)] string package, [MarshalAs(UnmanagedType.LPWStr)] string debugger, IntPtr environment);
  void DisableDebugging([MarshalAs(UnmanagedType.LPWStr)] string package);
  void Suspend([MarshalAs(UnmanagedType.LPWStr)] string package);
  void Resume([MarshalAs(UnmanagedType.LPWStr)] string package);
  void TerminateAllProcesses([MarshalAs(UnmanagedType.LPWStr)] string package);
}
[ComImport, Guid("B1AEC16F-2383-4852-B0E9-8F0B1DC66B4D")] public class PackageDebugSettings { }
public static class Life {
  static readonly IPackageDebugSettings S = (IPackageDebugSettings)new PackageDebugSettings();
  public static void Hold(string p) { S.EnableDebugging(p, null, IntPtr.Zero); }
  public static void Release(string p) { S.DisableDebugging(p); }
  public static void Sleep(string p) { S.Suspend(p); }
  public static void Wake(string p) { S.Resume(p); }
  public static void End(string p) { S.TerminateAllProcesses(p); }
}
'@
  # Asleep = every thread of the process is suspended; asked of Windows, not of the game.
  function Asleep { $q = Get-Process $exe -ErrorAction SilentlyContinue; $q -and -not ($q.Threads | Where-Object { $_.ThreadState -ne 'Wait' -or $_.WaitReason -ne 'Suspended' }) }
  function Wait-Asleep { foreach ($n in 1..20) { if (Asleep) { return $true }; Start-Sleep 1 }; return $false }
  $full = $p.PackageFullName
  $id = (Get-Process $exe).Id
  [Life]::Hold($full)
  $at = (Log-Text).Length
  [Life]::Sleep($full)
  $slept = Wait-Asleep
  Check $slept 'Windows put the game to sleep in the middle of the match'
  if (-not $slept) { [Life]::Release($full); return }
  Check (-not (Test-Path $marker)) 'asleep, the game left no sign of a crash'
  Start-Sleep 40
  $still = Get-Process $exe -ErrorAction SilentlyContinue
  Check ($still -and $still.Id -eq $id) 'it lived through 40 seconds of sleep'
  [Life]::Wake($full)
  Check (Wait-Log '\[CM\.System\] awake again' 60 $at) 'it woke up'
  $t = (Log-Text).Substring($at)
  Check ($t -match 'during a match: paused') 'the match waits behind the pause menu'
  Start-Sleep 15
  Save-Screen "$Out\awake.png"
  Check (Test-Path $marker) 'awake, it counts as running again'
  [Windows.Forms.SendKeys]::SendWait('{ENTER}')
  Start-Sleep 20
  Save-Screen "$Out\awake-and-on.png"
  $q = Get-Process $exe -ErrorAction SilentlyContinue
  Check ($q -and $q.Id -eq $id -and $q.Responding) 'after Enter on the pause menu it runs on'
  $t = (Log-Text).Substring($at)
  Check ($t -notmatch '(?m)^\w*Exception|device (removed|lost)|a real hang') 'no error in the log since the sleep'
  if ($q) {
    [Life]::Sleep($full)
    if (Wait-Asleep) {
      [Life]::End($full); Start-Sleep 5
      Check (-not (Get-Process $exe -ErrorAction SilentlyContinue) -and -not (Test-Path $marker)) 'ended while asleep, it left no sign of a crash'
    } else { Say 'NOT SHOWN' 'the second sleep, to end the game in it' }
  }
  [Life]::Release($full)
}

if ($Away -eq 'pad') {
  $i = [Diagnostics.ProcessStartInfo]::new("$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File `"$PSScriptRoot\pad.ps1`"")
  $i.RedirectStandardInput = $i.RedirectStandardOutput = $true; $i.UseShellExecute = $false; $i.CreateNoWindow = $true
  # Without this the older PowerShell looks for its modules in the newer one's folders.
  [void]$i.Environment.Remove('PSModulePath')
  $helper = [Diagnostics.Process]::Start($i)
  function Answer { $r = $helper.StandardOutput.ReadLineAsync(); if ($r.Wait(40000) -and $r.Result) { $r.Result } else { 'no: no answer' } }
  function Pad([string]$Order) { $helper.StandardInput.WriteLine($Order); $a = Answer; Write-Host "controller: $Order -> $a"; $a -eq 'done' }
  try {
    $a = Answer
    Write-Host "controller: $a"
    $at = (Log-Text).Length
    if ($a -ne 'ready' -or -not (Pad 'in')) { Say 'NOT SHOWN' "no make-believe controller on this machine ($a)"; return }
    if (-not (Wait-Log '\[CM\.System\] controller Added' 30 $at)) { Say 'NOT SHOWN' 'Windows made the controller, the game never heard of it'; return }
    Say 'RIGHT' 'the game saw the controller come'
    [void](Pad 'look 1'); Start-Sleep 2
    Save-Screen "$Out\pad-look.png"   # the prompts carry the controller's signs, the camera has turned
    [void](Pad 'press A'); Start-Sleep 2
    Save-Screen "$Out\pad-a.png"
    $at = (Log-Text).Length
    if (-not (Pad 'out')) { Say 'NOT SHOWN' 'the controller could not be pulled out'; return }
    Check (Wait-Log 'controller disconnected during a match: paused' 30 $at) 'controller out: the match is paused'
    Start-Sleep 5
    Save-Screen "$Out\pad-out.png"
    $at = (Log-Text).Length
    if (-not (Pad 'in')) { Say 'NOT SHOWN' 'the controller could not be plugged in again'; return }
    Check (Wait-Log 'controller reconnected: resumed' 30 $at) 'controller in again: the match goes on'
    Start-Sleep 5
    Save-Screen "$Out\pad-in-again.png"
  } finally {
    try { [void](Pad 'quit') } catch { }
    if (-not $helper.HasExited) { $helper.Kill() }
  }
}
