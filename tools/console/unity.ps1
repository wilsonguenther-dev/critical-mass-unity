# Unity on a GitHub Windows machine: install, sign in, run a build method, give the licence back.
# The sign-in is the one the other workflows use through GameCI (dist/platforms/windows/activate.ps1): the serial inside the
# licence file plus the account. Secrets come from the environment only. Unity's own sign-in logs stay in the machine's
# temporary folder, are never uploaded and are deleted; only plain lines are printed here.
param([Parameter(Mandatory)][ValidateSet('install','activate','run','return')][string]$Step,
      [string]$Project, [string]$Method, [string]$Log, [string[]]$More = @())
$ErrorActionPreference = 'Stop'
$root = 'C:\Unity'
$exe = "$root\Editor\Unity.exe"

function Run-Exe([string]$file, [string[]]$arguments, [int]$minutes) {
  $i = [System.Diagnostics.ProcessStartInfo]::new($file)
  $i.UseShellExecute = $false
  foreach ($a in $arguments) { $i.ArgumentList.Add($a) }
  $p = [System.Diagnostics.Process]::Start($i)
  if (-not $p.WaitForExit($minutes * 60000)) { $p.Kill($true); Write-Host "stopped after $minutes minutes"; return 124 }
  return $p.ExitCode
}

function Serial {
  if (-not $env:UNITY_LICENSE) { throw 'no licence in the environment' }
  $m = [regex]::Match($env:UNITY_LICENSE, '<DeveloperData Value="([^"]+)"')
  if (-not $m.Success) { throw 'the licence file has no serial' }
  $s = [Text.Encoding]::ASCII.GetString([Convert]::FromBase64String($m.Groups[1].Value)).Substring(4)
  Write-Host "::add-mask::$s"
  return $s
}

function Say-SignIn([string]$file) {
  if (-not (Test-Path $file)) { return }
  Select-String -Path $file -Pattern 'Successfully (activated|returned|processed)|License(s)? .*(return|activat)|\berror\b|failed|maximum' |
    ForEach-Object { $_.Line } | Where-Object { $_ -notmatch 'token|serial|password|username' } | Select-Object -Unique -First 15 | ForEach-Object { Write-Host "  $_" }
  Remove-Item $file -Force
}

switch ($Step) {
  'install' {
    $v = (Select-String -Path "$Project\ProjectSettings\ProjectVersion.txt" -Pattern 'WithRevision: (\S+) \((\w+)\)').Matches[0].Groups
    $base = "https://download.unity3d.com/download_unity/$($v[2].Value)"
    $files = @("Windows64EditorInstaller/UnitySetup64-$($v[1].Value).exe",
               "TargetSupportInstaller/UnitySetup-Universal-Windows-Platform-Support-for-Editor-$($v[1].Value).exe")
    foreach ($f in $files) {
      $to = Join-Path $env:RUNNER_TEMP (Split-Path $f -Leaf)
      $t = Get-Date
      & curl.exe -sSfL --retry 4 -o $to "$base/$f"
      if ($LASTEXITCODE) { throw "download failed: $f" }
      $sig = Get-AuthenticodeSignature $to
      Write-Host "$f $([math]::Round((Get-Item $to).Length / 1MB)) MB, signature $($sig.Status), $($sig.SignerCertificate.Subject.Split(',')[0])"
      if ($sig.Status -ne 'Valid') { throw 'the installer is not signed properly' }
      # NSIS: /D must be the last argument and unquoted.
      $p = Start-Process $to -ArgumentList '/S', "/D=$root" -Wait -PassThru
      Write-Host "  exit $($p.ExitCode), $([int]((Get-Date) - $t).TotalSeconds) s"
      Remove-Item $to -Force
    }
    if (-not (Test-Path $exe)) { throw 'Unity.exe is not there' }
    Get-ChildItem "$root\Editor\Data\PlaybackEngines" | ForEach-Object { Write-Host "  platform: $($_.Name)" }
  }
  'activate' {
    $serial = Serial
    New-Item -ItemType Directory -Force "$env:RUNNER_TEMP\blank\Assets" | Out-Null
    for ($try = 1; $try -le 4; $try++) {
      $l = "$env:RUNNER_TEMP\sign-in.log"
      $c = Run-Exe $exe @('-batchmode','-quit','-nographics','-username',$env:UNITY_EMAIL,'-password',$env:UNITY_PASSWORD,'-serial',$serial,'-projectPath',"$env:RUNNER_TEMP\blank",'-logFile',$l) 12
      Say-SignIn $l
      Write-Host "sign-in, attempt ${try}: exit $c"
      if ($c -eq 0) { exit 0 }
      Start-Sleep -Seconds (60 * $try)
    }
    exit 1
  }
  'run' {
    New-Item -ItemType Directory -Force (Split-Path $Log) | Out-Null
    $c = Run-Exe $exe (@('-batchmode','-quit','-nographics','-projectPath',$Project,'-buildTarget','WSAPlayer','-executeMethod',$Method,'-logFile',$Log) + $More) 150
    if (Test-Path $Log) {
      # The log goes into the run's files: take out anything secret first.
      $t = [IO.File]::ReadAllText($Log)
      foreach ($s in @($env:UNITY_EMAIL, $env:UNITY_PASSWORD, (Serial))) { if ($s) { $t = $t.Replace($s, '***') } }
      $t = $t -replace '(?im)^.*(access token|serial number).*$', '(line left out)'
      [IO.File]::WriteAllText($Log, $t)
      Select-String -Path $Log -Pattern '\[CM\.Console\]|error CS\d+|^Error |BuildFailed|Burst.*(error|fail|not found)|Shader error|error:' | ForEach-Object { $_.Line } | Select-Object -Unique -First 120
      if ($c) { Write-Host '--- end of the log'; Get-Content $Log -Tail 120 }
    }
    Write-Host "Unity exit $c"
    exit $c
  }
  'return' {
    if (-not (Test-Path $exe)) { Write-Host 'no Unity here, nothing to give back'; exit 0 }
    $l = "$env:RUNNER_TEMP\return.log"
    for ($try = 1; $try -le 3; $try++) {
      $c = Run-Exe $exe @('-batchmode','-quit','-nographics','-username',$env:UNITY_EMAIL,'-password',$env:UNITY_PASSWORD,'-returnlicense','-projectPath',"$env:RUNNER_TEMP\blank",'-logFile',$l) 8
      Say-SignIn $l
      Write-Host "licence given back, attempt ${try}: exit $c"
      if ($c -eq 0) { exit 0 }
      Start-Sleep -Seconds 20
    }
    exit 1
  }
}
