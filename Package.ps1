[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression.FileSystem
$folder=Join-Path $PSScriptRoot 'Release\K-Optimize\1.6.1'
$exe=Join-Path $folder 'K-Optimize.exe'
$expected=(Get-Content -LiteralPath (Join-Path $folder 'SHA256.txt') -Raw).Split(' ')[0]
if ($expected -notmatch '^[A-Fa-f0-9]{64}$') {throw 'Build the portable binary first.'}
$docs='README.md','GUIDE.md','SAFETY.md','OPTIMIZATIONS.md','CHANGELOG.md','TEST_REPORT.md','LICENSE','DOTNET-LICENSE.txt','THIRD-PARTY-NOTICES.txt'
Copy-Item -LiteralPath $docs -Destination $folder
$images=Get-Item -LiteralPath 'docs/banner.svg','docs/download.svg','docs/dashboard.png','docs/gaming.png','docs/profiles.png','docs/cleanup.png','docs/quick-actions.png'
$gallery=Join-Path $folder 'docs'
New-Item -Path $gallery -ItemType Directory -Force | Out-Null
Copy-Item -LiteralPath $images.FullName -Destination $gallery
Copy-Item -LiteralPath 'SECURITY.md','CONTRIBUTING.md','ROADMAP.md' -Destination $folder
$files=Get-ChildItem App,Tests -File | Where-Object Extension -In '.cs','.xaml','.csproj','.ico','.manifest'
$files+=Get-Item -LiteralPath ($docs+@('Build.ps1','Package.ps1','.gitignore','.gitattributes','SECURITY.md','CONTRIBUTING.md','ROADMAP.md'))
$files+=Get-Item -LiteralPath 'docs/banner.svg','docs/download.svg','docs/dashboard.png','docs/gaming.png','docs/profiles.png','docs/cleanup.png','docs/quick-actions.png','.github/ISSUE_TEMPLATE/test-report.yml'
$release=Join-Path $PSScriptRoot 'Release'
$sourceZip=Join-Path $release 'K-Optimize-1.6.1-source.zip'
$portableZip=Join-Path $release 'K-Optimize-1.6.1-win-x64.zip'
function Write-ProjectArchive {
    param([string]$Path,[object[]]$Items,[string]$Root)
    $tmp=Join-Path $release ([IO.Path]::GetRandomFileName())
    $archive=[IO.Compression.ZipFile]::Open($tmp,'Create')
    try{
        foreach ($item in $Items) {
            $relative=$item.FullName.Substring($Root.Length+1).Replace('\','/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$item.FullName,$relative,[IO.Compression.CompressionLevel]::Fastest) | Out-Null
        }
    }finally{$archive.Dispose()}
    $review=[IO.Compression.ZipFile]::OpenRead($tmp)
    try{
        if ($review.Entries.Count -ne $Items.Length) {throw 'Invalid entry count.'}
        if ($Path -eq $portableZip){
            $entry=$review.GetEntry('1.6.1/K-Optimize.exe')
            $stream=$entry.Open()
            try{if((Get-FileHash -InputStream $stream -Algorithm SHA256).Hash -ne $expected){throw 'Executable checksum mismatch.'}}
            finally{$stream.Dispose()}
        }
    }finally{$review.Dispose()}
    if(Test-Path -LiteralPath $Path){Move-Item -LiteralPath $tmp -Destination $Path -Force}
    else{[IO.File]::Move($tmp,$Path)}
    Get-Item -LiteralPath $Path | Select-Object Name,Length
}
Write-ProjectArchive -Path $sourceZip -Items $files -Root $PSScriptRoot
$portable=Get-Item -LiteralPath ($docs+@('K-Optimize.exe','SHA256.txt') | ForEach-Object {Join-Path $folder $_})
$portable+=Get-Item -LiteralPath ($images.Name | ForEach-Object {Join-Path $gallery $_})
$portable+=Get-Item -LiteralPath (Join-Path $folder 'CONTRIBUTING.md'),(Join-Path $folder 'SECURITY.md'),(Join-Path $folder 'ROADMAP.md')
Write-ProjectArchive -Path $portableZip -Items $portable -Root (Split-Path -Parent $folder)
$hashes=foreach($file in $portableZip,$sourceZip,$exe){
    (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash+'  '+[IO.Path]::GetFileName($file)
}
Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding ascii -Value $hashes
