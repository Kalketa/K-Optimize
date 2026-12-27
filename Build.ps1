[CmdletBinding()]
param([string]$Sdk = "dotnet", [string]$OfflineFeed, [switch]$ReadOnlyChecks, [switch]$Screenshots)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
function Invoke-ProjectSdk {
    & $Sdk @args
    if ($LASTEXITCODE -ne 0) {throw "dotnet failed ($LASTEXITCODE)"}
}
$restore=@()
if ($OfflineFeed) {$restore+=("-p:RestoreSources="+(Resolve-Path -LiteralPath $OfflineFeed).Path); $restore+="-p:NuGetAudit=false"}
Invoke-ProjectSdk build Tests/Tests.csproj -c Release '-p:UseSharedCompilation=false' @restore
$checks=@()
if ($ReadOnlyChecks -or $Screenshots) {$checks+='--read-only'}
if ($Screenshots) {$checks+='--screenshots'}
Invoke-ProjectSdk Tests/bin/Release/net10.0-windows/win-x64/Tests.dll @checks
$dest=Join-Path $PSScriptRoot 'Release\K-Optimize\1.6.1'
Invoke-ProjectSdk publish App/K-Optimize.csproj -c Release -r win-x64 --self-contained true '-p:UseSharedCompilation=false' '-p:PublishSingleFile=true' '-p:IncludeNativeLibrariesForSelfExtract=true' '-p:PublishTrimmed=false' '-p:DebugType=None' '-p:DebugSymbols=false' -o $dest @restore
$binary=Join-Path $dest 'K-Optimize.exe'
if (!(Test-Path -LiteralPath $binary)) {throw 'Publish failed'}
foreach ($file in 'README.md','GUIDE.md','SAFETY.md','OPTIMIZATIONS.md','CHANGELOG.md','TEST_REPORT.md','ROADMAP.md','LICENSE','DOTNET-LICENSE.txt','THIRD-PARTY-NOTICES.txt'){
    if(Test-Path -LiteralPath $file){Copy-Item -LiteralPath $file -Destination $dest}
}
$checksum = Get-FileHash -LiteralPath $binary -Algorithm SHA256
Set-Content -LiteralPath (Join-Path $dest 'SHA256.txt') -Encoding ascii -Value ($checksum.Hash+'  K-Optimize.exe')
$checksum
