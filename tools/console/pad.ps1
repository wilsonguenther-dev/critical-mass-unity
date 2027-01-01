# A make-believe controller for away.ps1, through Windows' own input injection. Runs in Windows PowerShell 5.1 (the newer one cannot
# reach these classes) and needs an administrator. One order per line on the input, one answer per line: in, out, press A, look 1, quit.
$ErrorActionPreference = 'Stop'
$say = { param($t) [Console]::Out.WriteLine($t); [Console]::Out.Flush() }
try {
  [void][Windows.UI.Input.Preview.Injection.InputInjector, Windows.UI.Input.Preview.Injection, ContentType = WindowsRuntime]
  [void][Windows.UI.Input.Preview.Injection.InjectedInputGamepadInfo, Windows.UI.Input.Preview.Injection, ContentType = WindowsRuntime]
  [void][Windows.Gaming.Input.GamepadButtons, Windows.Gaming.Input, ContentType = WindowsRuntime]
  $injector = [Windows.UI.Input.Preview.Injection.InputInjector]::TryCreate()
  if ($injector) { & $say 'ready' } else { & $say 'no: Windows gives no injector here' }
} catch { & $say "no: $($_.Exception.Message)" }
function Send([string]$Buttons, [double]$LookX) {
  $i = New-Object Windows.UI.Input.Preview.Injection.InjectedInputGamepadInfo
  $i.Buttons = [Windows.Gaming.Input.GamepadButtons]$Buttons
  $i.RightThumbstickX = $LookX
  $injector.InjectGamepadInput($i)
}
while ($null -ne ($line = [Console]::In.ReadLine())) {
  try {
    $w = $line.Trim() -split ' '
    switch ($w[0]) {
      'in' { $injector.InitializeGamepadInjection(); Send 'None' 0 }
      'out' { $injector.UninitializeGamepadInjection() }
      'press' { Send $w[1] 0; Start-Sleep -Milliseconds 1200; Send 'None' 0 }   # long: this machine draws three pictures a second
      'look' { Send 'None' ([double]$w[1]); Start-Sleep 3; Send 'None' 0 }
      'quit' { & $say 'bye'; exit 0 }
    }
    & $say 'done'
  } catch { & $say "no: $($_.Exception.Message)" }
}
