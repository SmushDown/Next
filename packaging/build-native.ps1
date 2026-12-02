param([string]$WebViewSdkDirectory,[string]$NsisDirectory,[string]$SevenZip,[switch]$SkipPortable)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$sourceDirectory = Split-Path $PSScriptRoot -Parent
$releaseDirectory = Join-Path $sourceDirectory 'release'
$cacheDirectory = Join-Path $releaseDirectory 'cache'
$workDirectory = Join-Path $releaseDirectory ('native-' + [guid]::NewGuid().ToString('N'))
$payload = Join-Path $workDirectory 'payload'
New-Item -ItemType Directory -Path $releaseDirectory,$cacheDirectory,$payload -Force | Out-Null
$version = (Get-Content (Join-Path $sourceDirectory 'package.json') -Raw -Encoding UTF8 | ConvertFrom-Json).version
if (-not $SevenZip) {
  $command = Get-Command 7z -ErrorAction SilentlyContinue
  if ($command) { $SevenZip = $command.Source } else { $SevenZip = 'C:\Program Files\7-Zip\7z.exe' }
}
if (-not (Test-Path -LiteralPath $SevenZip)) { throw '7-Zip is required.' }
if (-not $WebViewSdkDirectory) {
  $sdkVersion = '1.0.4370.26'
  $archive = Join-Path $cacheDirectory "webview2-$sdkVersion.nupkg"
  if (-not (Test-Path $archive)) { Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$sdkVersion/microsoft.web.webview2.$sdkVersion.nupkg" -OutFile $archive -UseBasicParsing }
  if ((Get-FileHash $archive -Algorithm SHA256).Hash -ine '1c0dacac84b70109b3fd42f90c53a0ba942abc3a87590d7a4e0ccd86e4a06cf4') { throw 'WebView2 SDK checksum mismatch.' }
  $WebViewSdkDirectory = Join-Path $workDirectory 'webview-sdk'
  & $SevenZip x $archive "-o$WebViewSdkDirectory" -y -bso0 -bsp0
  if ($LASTEXITCODE -ne 0) { throw 'SDK extraction failed.' }
}
if (-not $NsisDirectory) {
  $archive = Join-Path $cacheDirectory 'nsis-3.0.4.1.7z'
  if (-not (Test-Path $archive)) { Invoke-WebRequest 'https://github.com/electron-userland/electron-builder-binaries/releases/download/nsis-3.0.4.1/nsis-3.0.4.1.7z' -OutFile $archive -UseBasicParsing }
  if ((Get-FileHash $archive -Algorithm SHA256).Hash -ine '9877df902530f96357d13a7a31ae2b9df67f48b11ffc9a1700a7c961574ec5fa') { throw 'NSIS checksum mismatch.' }
  $NsisDirectory = Join-Path $workDirectory 'nsis'
  & $SevenZip x $archive "-o$NsisDirectory" -y -bso0 -bsp0
  if ($LASTEXITCODE -ne 0) { throw 'NSIS extraction failed.' }
}
$framework = Join-Path ([Environment]::GetFolderPath('Windows')) 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$sdkLib = Join-Path $WebViewSdkDirectory 'lib\net462'
Push-Location $sourceDirectory
try {
  & node tests/next-core.test.cjs
  if ($LASTEXITCODE -ne 0) { throw 'UI data tests failed.' }
  & node tests/native-bridge.test.cjs
  if ($LASTEXITCODE -ne 0) { throw 'Native bridge tests failed.' }
  $testExe = Join-Path $workDirectory 'StoreTests.exe'
  & $compiler /nologo /target:exe /codepage:65001 /utf8output "/out:$testExe" /reference:System.Web.Extensions.dll (Join-Path $sourceDirectory 'native\Store.cs') (Join-Path $sourceDirectory 'native\StoreTests.cs')
  if ($LASTEXITCODE -ne 0) { throw 'Native tests did not compile.' }
  & $testExe (Join-Path $workDirectory 'test-profile')
  if ($LASTEXITCODE -ne 0) { throw 'Native data tests failed.' }
  $compile = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/utf8output',"/out:$(Join-Path $payload 'Next.exe')","/win32icon:$(Join-Path $sourceDirectory 'build\Next.ico')","/win32manifest:$(Join-Path $sourceDirectory 'native\app.manifest')",'/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Web.Extensions.dll','/reference:System.Xaml.dll',"/reference:$(Join-Path $framework 'WPF\WindowsBase.dll')","/reference:$(Join-Path $framework 'WPF\PresentationCore.dll')","/reference:$(Join-Path $framework 'WPF\PresentationFramework.dll')","/reference:$(Join-Path $sdkLib 'Microsoft.Web.WebView2.Core.dll')","/reference:$(Join-Path $sdkLib 'Microsoft.Web.WebView2.Wpf.dll')",'native/Store.cs','native/Program.cs','native/Window.cs','native/AssemblyInfo.cs')
  $compile = $compile | ForEach-Object { if ($_ -like 'native/*.cs') { Join-Path $sourceDirectory $_ } else { $_ } }
  & $compiler @compile
  if ($LASTEXITCODE -ne 0) { throw 'Native build failed.' }
  Copy-Item -LiteralPath (Join-Path $sdkLib 'Microsoft.Web.WebView2.Core.dll'),(Join-Path $sdkLib 'Microsoft.Web.WebView2.Wpf.dll'),(Join-Path $WebViewSdkDirectory 'runtimes\win-x64\native\WebView2Loader.dll'),'native/Next.exe.config' -Destination $payload
  New-Item -ItemType Directory (Join-Path $payload 'src') | Out-Null
  foreach ($file in @('index.html','app.js','next-core.js','native-bridge.js','styles.css','minimal.css','themes.css')) { Copy-Item -LiteralPath (Join-Path 'src' $file) -Destination (Join-Path $payload 'src') }
  Copy-Item -LiteralPath 'LICENSE','NOTICE.md' -Destination $payload
  Copy-Item -LiteralPath (Join-Path $WebViewSdkDirectory 'LICENSE.txt') -Destination (Join-Path $payload 'WebView2-LICENSE.txt')
  Copy-Item -LiteralPath (Join-Path $WebViewSdkDirectory 'NOTICE.txt') -Destination (Join-Path $payload 'WebView2-NOTICE.txt')
  & node packaging/native-manifest.cjs $payload
  if ($LASTEXITCODE -ne 0) { throw 'Manifest validation failed.' }
  $buildExe = Join-Path $workDirectory "Next-Setup-$version-x64.exe"
  & (Join-Path $NsisDirectory 'makensis.exe') /V3 "/DVERSION=$version" /DNATIVE=1 "/DSOURCE_DIR=$sourceDirectory" "/DPAYLOAD=$payload" "/DUNINSTALL_INCLUDE=$(Join-Path $workDirectory 'uninstall-files.nsh')" "/DOUTPUT=$buildExe" packaging/windows-installer.nsi
  if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
  $installer = Join-Path $releaseDirectory "Next-Setup-$version-x64.exe"
  Move-Item -LiteralPath $buildExe -Destination $installer -Force
  Copy-Item -LiteralPath (Join-Path $workDirectory 'payload-manifest.json') -Destination (Join-Path $releaseDirectory 'payload-manifest.json') -Force
  $artifacts = @($installer)
  if (-not $SkipPortable) {
    $zip = Join-Path $releaseDirectory "Next-$version-win-x64.zip"
    Push-Location $payload
    try { & $SevenZip a -tzip $zip '.\*' -mx=9 -bso0 -bsp0 }
    finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { throw 'ZIP creation failed.' }
    $artifacts += $zip
  }
  $hashes = $artifacts | ForEach-Object { (Get-FileHash $_ -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_) }
  [IO.File]::WriteAllLines((Join-Path $releaseDirectory 'SHA256SUMS.txt'), [string[]]$hashes)
  Write-Host "Native payload: $payload"
  $artifacts | ForEach-Object { Write-Host $_ }
}
finally { Pop-Location }
