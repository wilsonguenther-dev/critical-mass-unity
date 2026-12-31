# Compiles the Visual Studio project Unity wrote (Master, x64), signs the package with a certificate made here and thrown away,
# checks it, and lays out the folder the run uploads.
param([Parameter(Mandatory)][string]$Export, [Parameter(Mandatory)][string]$Out, [Parameter(Mandatory)][string]$Logs, [string]$Publisher = 'CN=Test Build')
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Out, $Logs | Out-Null
$sln = (Get-ChildItem $Export -Filter *.sln | Select-Object -First 1).FullName
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -property installationPath
$msbuild = "$vs\MSBuild\Current\Bin\amd64\MSBuild.exe"
Write-Host "solution $sln, Visual Studio at $vs"
$t = Get-Date
& $msbuild $sln /m /nologo /v:minimal /p:Configuration=Master /p:Platform=x64 /p:AppxBundle=Never /p:UapAppxPackageBuildMode=SideloadOnly `
  /p:GenerateAppxPackageOnBuild=true /p:AppxPackageSigningEnabled=false "/p:AppxPackageDir=$env:RUNNER_TEMP\appx\" "/flp:logfile=$Logs\msbuild.log;verbosity=normal" |
  Select-Object -Last 60
$code = $LASTEXITCODE
Write-Host "MSBuild exit $code after $([int]((Get-Date) - $t).TotalSeconds) s"
if ($code) { Select-String -Path "$Logs\msbuild.log" -Pattern ': (fatal )?error' | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique -First 40; exit $code }

Get-ChildItem "$env:RUNNER_TEMP\appx" -Recurse -File | ForEach-Object { Write-Host "  $($_.FullName.Substring($env:RUNNER_TEMP.Length)) $($_.Length)" }
$pkg = Get-ChildItem "$env:RUNNER_TEMP\appx" -Recurse -File -Include *.appx, *.msix | Where-Object { $_.FullName -notmatch '\\Dependencies\\' }
if (@($pkg).Count -ne 1) { throw "$(@($pkg).Count) packages, one expected" }
$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" | Sort-Object FullName | Select-Object -Last 1 -ExpandProperty FullName
$cert = New-SelfSignedCertificate -Type Custom -Subject $Publisher -KeyUsage DigitalSignature -FriendlyName 'test build' -NotAfter (Get-Date).AddYears(2) `
  -CertStoreLocation Cert:\CurrentUser\My -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
try {
  & $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $pkg.FullName
  if ($LASTEXITCODE) { throw 'signing failed' }
  Export-Certificate -Cert $cert -FilePath "$Out\test-certificate.cer" | Out-Null   # the public half only
} finally { Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey -Force }
$sig = Get-AuthenticodeSignature $pkg.FullName
Write-Host "signed by $($sig.SignerCertificate.Subject)"

Copy-Item $pkg.FullName $Out
New-Item -ItemType Directory -Force "$Out\Dependencies" | Out-Null
Get-ChildItem "$env:RUNNER_TEMP\appx" -Recurse -File -Include *.appx, *.msix | Where-Object { $_.FullName -match '\\Dependencies\\x64\\' } | Copy-Item -Destination "$Out\Dependencies"
