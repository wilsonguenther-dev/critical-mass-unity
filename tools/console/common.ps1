# Shared by try_demo.ps1, try.ps1 and away.ps1.
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
function Save-Screen([string]$File) {
  try {
    $b = [Windows.Forms.SystemInformation]::VirtualScreen
    $bmp = [Drawing.Bitmap]::new($b.Width, $b.Height); [Drawing.Graphics]::FromImage($bmp).CopyFromScreen($b.Left, $b.Top, 0, 0, $bmp.Size); $bmp.Save([IO.Path]::GetFullPath($File, (Get-Location).Path))
  } catch { Write-Host "no picture of the screen: $_" }
}
# Said BEFORE each thing that could hang, and kept in steps.txt: after a hang its last line is where it stands.
function Note([string]$Text) {
  $line = "$((Get-Date).ToString('HH:mm:ss')) $Text"
  Write-Host $line
  Add-Content "$Out\steps.txt" $line
}
# A second process that does what may never come back. One order per line in, one answer per line out.
function Start-Helper([string]$File) {
  $i = [Diagnostics.ProcessStartInfo]::new("$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe", "-NoProfile -MTA -ExecutionPolicy Bypass -File `"$PSScriptRoot\$File`"")
  $i.RedirectStandardInput = $i.RedirectStandardOutput = $true; $i.UseShellExecute = $false; $i.CreateNoWindow = $true
  [void]$i.Environment.Remove('PSModulePath')   # else the older PowerShell looks for its modules in the newer one's folders
  [Diagnostics.Process]::Start($i)
}
# Gives an order ('' = only listen for the first word) and waits at most so long; a helper that does not answer is ended.
function Ask($Helper, [string]$Order, [int]$Seconds = 25) {
  if ($Helper.HasExited) { return 'no: the helper is gone' }
  Note "helper: $(if ($Order) { $Order } else { 'start' })"
  if ($Order) { $Helper.StandardInput.WriteLine($Order) }
  $r = $Helper.StandardOutput.ReadLineAsync()
  $a = if ($r.Wait($Seconds * 1000) -and $r.Result) { $r.Result } else { $Helper.Kill(); "no: no answer in $Seconds s" }
  Note "helper: -> $a"
  return $a
}
function Copy-GameFiles([string]$Data, [string]$To) {
  foreach ($d in 'LocalState', 'TempState') { if (Test-Path "$Data\$d") { Copy-Item "$Data\$d" "$To\$d" -Recurse -Force -ErrorAction SilentlyContinue } }
}
