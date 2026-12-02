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
$reports = @()
foreach ($phase in @('initial', 'restart')) {
  $phaseFile = Join-Path $TestDirectory ($phase + '-report.json')
  $arguments = @('--smoke-webview', ('--data-dir="' + $profile + '"'), ('--report="' + $phaseFile + '"'))
  if ($phase -eq 'restart') { $arguments += '--smoke-resume' }
  $process = Start-Process -FilePath $Executable -ArgumentList $arguments -WindowStyle Hidden -PassThru
  if (-not $process.WaitForExit(55000)) {
    Stop-Process -Id $process.Id
    throw "Native $phase integration test exceeded its time limit."
  }
  if (-not (Test-Path -LiteralPath $phaseFile)) { throw "Native $phase test failed without a report: $TestDirectory" }
  Copy-Item -LiteralPath $phaseFile -Destination $reportFile -Force
  $report = Get-Content -LiteralPath $phaseFile -Raw -Encoding UTF8 | ConvertFrom-Json
  if ($process.ExitCode -ne 0 -or -not $report.ok -or -not $report.quitRequested) { throw "Native $phase integration test failed: $phaseFile" }
  $reports += $report
}
$result = [ordered]@{ ok = $true; restarted = $true; tasks = $reports[1].tasks; themes = $reports[0].themes; transparency = $reports[1].transparency; phases = $reports }
$result | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $reportFile -Encoding UTF8
Write-Host 'PASS: native menu layout, All view, task creation, seven themes, transparency and persistence after restart.'
Get-Content -LiteralPath $reportFile -Encoding UTF8
