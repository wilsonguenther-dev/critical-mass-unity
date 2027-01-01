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
function Copy-GameFiles([string]$Data, [string]$To) {
  foreach ($d in 'LocalState', 'TempState') { if (Test-Path "$Data\$d") { Copy-Item "$Data\$d" "$To\$d" -Recurse -Force -ErrorAction SilentlyContinue } }
}
