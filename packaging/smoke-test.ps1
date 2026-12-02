param(
  [Parameter(Mandatory=$true)][string]$Installer,
  [Parameter(Mandatory=$true)][string]$Manifest,
  [string]$ReportFile,
  [string]$TestDirectory = (Join-Path $env:TEMP ('next-smoke-' + [guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $TestDirectory) { throw 'TestDirectory must not already exist.' }
$process = Start-Process -FilePath $Installer -ArgumentList @('/S','/TESTMODE=1',('/D=' + $TestDirectory)) -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Installer failed: $($process.ExitCode)" }
$expected = Get-Content -LiteralPath $Manifest -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($file in $expected) {
  $actual = Get-FileHash -LiteralPath (Join-Path $TestDirectory $file.file) -Algorithm SHA256
  if ($actual.Hash -ine $file.sha256) { throw ('Payload mismatch: ' + $file.file) }
}
$installed = Get-ChildItem -LiteralPath $TestDirectory -Recurse -File
$installedBytes = ($installed | Measure-Object -Property Length -Sum).Sum
New-Item -ItemType Directory -Path (Join-Path $TestDirectory 'data') -Force | Out-Null
$sentinel = Join-Path $TestDirectory 'data\keep.txt'
'Synthetic data preservation sentinel' | Set-Content -LiteralPath $sentinel
$uninstaller = Join-Path $TestDirectory 'Uninstall Next.exe'
$process = Start-Process -FilePath $uninstaller -ArgumentList @('/S','/TESTMODE=1',('_?=' + $TestDirectory)) -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Uninstaller failed: $($process.ExitCode)" }
if (Test-Path -LiteralPath (Join-Path $TestDirectory 'Next.exe')) { throw 'Application not removed.' }
if (-not (Test-Path -LiteralPath $sentinel)) { throw 'Data preservation check failed.' }
if ($ReportFile) {
  $report = [ordered]@{
    installerBytes = (Get-Item -LiteralPath $Installer).Length
    payloadBytes = ($expected | Measure-Object -Property bytes -Sum).Sum
    installedBytes = $installedBytes
    installedFiles = $installed.Count
    payloadHashesVerified = $expected.Count
    installPassed = $true
    uninstallPassed = $true
    userDataPreserved = $true
  }
  $report | ConvertTo-Json | Set-Content -LiteralPath $ReportFile -Encoding UTF8
}
Write-Host "PASS: $($expected.Count) payload hashes, silent install/uninstall, user data retained."
