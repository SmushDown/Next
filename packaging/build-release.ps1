param(
  [string]$RuntimeDirectory,
  [string]$NsisDirectory,
  [string]$SevenZip,
  [switch]$SkipPortable
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$sourceDirectory = Split-Path $PSScriptRoot -Parent
$outputDirectory = Join-Path $sourceDirectory 'release'
$cacheDirectory = Join-Path $outputDirectory 'cache'
$workDirectory = Join-Path $outputDirectory ('work-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $outputDirectory,$cacheDirectory,$workDirectory -Force | Out-Null
$package = Get-Content -LiteralPath (Join-Path $sourceDirectory 'package.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$version = $package.version
$electronVersion = '44.7.0'
if (-not $SevenZip) {
  $zipCommand = Get-Command 7z -ErrorAction SilentlyContinue
  if ($zipCommand) { $SevenZip = $zipCommand.Source }
  elseif (Test-Path 'C:\Program Files\7-Zip\7z.exe') { $SevenZip = 'C:\Program Files\7-Zip\7z.exe' }
  else { throw 'Install 7-Zip or provide -SevenZip.' }
}

if (-not $RuntimeDirectory) {
  $archiveName = "electron-v$electronVersion-win32-x64.zip"
  $archivePath = Join-Path $cacheDirectory $archiveName
  $downloadBase = "https://github.com/electron/electron/releases/download/v$electronVersion"
  $checksums = (Invoke-WebRequest -Uri "$downloadBase/SHASUMS256.txt" -UseBasicParsing).Content
  $checksumLine = ($checksums -split "`n" | Where-Object { $_.Trim().EndsWith($archiveName) } | Select-Object -First 1)
  if (-not $checksumLine) { throw 'Official Electron checksum not found.' }
  $expectedHash = ($checksumLine.Trim() -split '\s+')[0]
  if (-not (Test-Path $archivePath)) { Invoke-WebRequest -Uri "$downloadBase/$archiveName" -OutFile $archivePath -UseBasicParsing }
  if ((Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash -ine $expectedHash) { throw 'Electron archive checksum mismatch.' }
  $RuntimeDirectory = Join-Path $workDirectory 'electron'
  Expand-Archive -LiteralPath $archivePath -DestinationPath $RuntimeDirectory
}

if (-not $NsisDirectory) {
  $nsisArchive = Join-Path $cacheDirectory 'nsis-3.0.4.1.7z'
  $nsisHash = '9877df902530f96357d13a7a31ae2b9df67f48b11ffc9a1700a7c961574ec5fa'
  if (-not (Test-Path $nsisArchive)) {
    Invoke-WebRequest -Uri 'https://github.com/electron-userland/electron-builder-binaries/releases/download/nsis-3.0.4.1/nsis-3.0.4.1.7z' -OutFile $nsisArchive -UseBasicParsing
  }
  if ((Get-FileHash -LiteralPath $nsisArchive -Algorithm SHA256).Hash -ine $nsisHash) { throw 'NSIS archive checksum mismatch.' }
  $NsisDirectory = Join-Path $workDirectory 'nsis'
  & $SevenZip x $nsisArchive "-o$NsisDirectory" -y -bso0 -bsp0
  if ($LASTEXITCODE -ne 0) { throw 'Could not extract NSIS.' }
}

Push-Location $sourceDirectory
try {
  & node tests/next-core.test.cjs
  if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
  & node tests/storage.test.cjs
  if ($LASTEXITCODE -ne 0) { throw 'Storage tests failed.' }
  $payload = Join-Path $workDirectory 'payload'
  & node packaging/stage-release.cjs $RuntimeDirectory $payload
  if ($LASTEXITCODE -ne 0) { throw 'Release staging failed.' }
  Copy-Item -LiteralPath (Join-Path $workDirectory 'payload-manifest.json') -Destination (Join-Path $outputDirectory 'payload-manifest.json')
  $installerPath = Join-Path $outputDirectory "Next-Electron-Setup-$version-x64.exe"
  $installerBuildPath = Join-Path $workDirectory "Next-Electron-Setup-$version-x64.exe"
  & (Join-Path $NsisDirectory 'makensis.exe') /V3 "/DVERSION=$version" "/DSOURCE_DIR=$sourceDirectory" "/DPAYLOAD=$payload" "/DUNINSTALL_INCLUDE=$(Join-Path $workDirectory 'uninstall-files.nsh')" "/DOUTPUT=$installerBuildPath" (Join-Path $PSScriptRoot 'windows-installer.nsi')
  if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
  Move-Item -LiteralPath $installerBuildPath -Destination $installerPath -Force
  $artifacts = @($installerPath)
  if (-not $SkipPortable) {
    $portablePath = Join-Path $outputDirectory "Next-Electron-$version-win-x64.zip"
    Push-Location $payload
    try { & $SevenZip a -tzip $portablePath '.\*' -mx=5 -bso0 -bsp0 }
    finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { throw 'Portable archive failed.' }
    $artifacts += $portablePath
  }
  $hashLines = $artifacts | ForEach-Object { ((Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_)) }
  [IO.File]::WriteAllLines((Join-Path $outputDirectory 'SHA256SUMS.txt'), [string[]]$hashLines)
  $artifacts | ForEach-Object { Write-Host $_ }
}
finally { Pop-Location }
