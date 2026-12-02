param(
  [Parameter(Mandatory=$true)][string]$Executable,
  [string]$TestDirectory = (Join-Path $env:TEMP ('next-webview-test-' + [guid]::NewGuid().ToString('N'))),
  [switch]$InstallRuntime
)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $TestDirectory) { throw 'A fresh test directory is required.' }
$Executable = (Resolve-Path -LiteralPath $Executable).Path
New-Item -ItemType Directory -Path $TestDirectory | Out-Null
$check = Start-Process -FilePath $Executable -ArgumentList '--check-runtime' -WindowStyle Hidden -Wait -PassThru
if ($check.ExitCode -ne 0 -and $InstallRuntime) {
  $setup = Start-Process -FilePath $Executable -ArgumentList '--install-runtime' -WindowStyle Hidden -Wait -PassThru
  if ($setup.ExitCode -ne 0) { throw 'Microsoft WebView2 installation failed.' }
} elseif ($check.ExitCode -ne 0) { throw 'Microsoft WebView2 runtime is missing.' }
$reportFile = Join-Path $TestDirectory 'report.json'
$profile = Join-Path $TestDirectory 'profile'
$arguments = @('--smoke-webview', ('--data-dir="' + $profile + '"'), ('--report="' + $reportFile + '"'))
$process = Start-Process -FilePath $Executable -ArgumentList $arguments -WindowStyle Hidden -PassThru
if (-not $process.WaitForExit(55000)) {
  Stop-Process -Id $process.Id
  throw 'Native integration test exceeded its time limit.'
}
if (-not (Test-Path -LiteralPath $reportFile)) { throw "Native test failed without a report: $TestDirectory" }
$report = Get-Content -LiteralPath $reportFile -Raw -Encoding UTF8 | ConvertFrom-Json
if ($process.ExitCode -ne 0 -or -not $report.ok) { throw "Native integration test failed: $reportFile" }
Write-Host 'PASS: native WebView2 renderer, theme menu, appearance persistence and task save.'
Get-Content -LiteralPath $reportFile -Encoding UTF8
