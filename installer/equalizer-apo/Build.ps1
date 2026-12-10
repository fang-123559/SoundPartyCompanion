[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$CompilerPath,
    [Parameter(Mandatory)][string]$ReleaseDirectory
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$work = Join-Path $root 'artifacts\equalizer-apo'
$upstream = Join-Path $work 'upstream'
$payload = Join-Path $work 'payload'
$setupOutput = Join-Path $work 'setup'
$cache = Join-Path $root '.tools\cache'
$tools = Join-Path $root '.tools\7zip-25.01'
New-Item -ItemType Directory -Force -Path $upstream, $payload, $setupOutput, $cache, $tools, $ReleaseDirectory | Out-Null

function Get-VerifiedAsset {
    param([string]$Destination, [string]$Hash, [string[]]$Urls, [string]$Algorithm = 'SHA256')

    if ((Test-Path -LiteralPath $Destination -PathType Leaf) -and
        (Get-FileHash -LiteralPath $Destination -Algorithm $Algorithm).Hash -eq $Hash) {
        return
    }

    $partial = "$Destination.partial"
    try {
        foreach ($url in $Urls) {
            & curl.exe --ssl-revoke-best-effort --fail --silent --show-error --location --connect-timeout 15 --max-time 240 `
                --output $partial $url
            if ($LASTEXITCODE -eq 0 -and (Get-FileHash -LiteralPath $partial -Algorithm $Algorithm).Hash -eq $Hash) {
                Move-Item -LiteralPath $partial -Destination $Destination -Force
                return
            }
        }
        throw "Could not retrieve a $Algorithm-verified copy of $([IO.Path]::GetFileName($Destination))."
    } finally {
        if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Force }
    }
}

$bootstrap = Join-Path $cache '7zr-25.01.exe'
$sevenZipInstaller = Join-Path $cache '7z2501-x64.exe'
$sevenZip = Join-Path $tools '7z.exe'
Get-VerifiedAsset $bootstrap '27CBE3D5804AD09E90BBCAA916DA0D5C3B0BE9462D0E0FB6CB54BE5ED9030875' `
    @('https://github.com/ip7z/7zip/releases/download/25.01/7zr.exe')
Get-VerifiedAsset $sevenZipInstaller '78AFA2A1C773CAF3CF7EDF62F857D2A8A5DA55FB0FFF5DA416074C0D28B2B55F' `
    @('https://github.com/ip7z/7zip/releases/download/25.01/7z2501-x64.exe')
& $bootstrap x $sevenZipInstaller "-o$tools" -y -bso0 7z.exe 7z.dll
if ($LASTEXITCODE -ne 0) { throw 'Could not extract the verified 7-Zip build tool.' }

$apoInstaller = Join-Path $upstream 'EqualizerAPO-x64-1.4.2.exe'
$apoSource = Join-Path $upstream 'EqualizerAPO-src-1.4.2.zip'
$fftwSource = Join-Path $upstream 'fftw-3.3.10.tar.gz'
$sndFileSource = Join-Path $upstream 'libsndfile-1.2.2.tar.xz'
$apoLicense = Join-Path $setupOutput 'EqualizerAPO-LICENSE.txt'
$fftwLicense = Join-Path $setupOutput 'FFTW-COPYING.txt'
$sndFileLicense = Join-Path $setupOutput 'libsndfile-COPYING.txt'
Get-VerifiedAsset $apoInstaller '7403BE7427BBE1936A40DDED082829B6E217FC4F5990FEE5CBA501F0AE055AFA' @(
    'https://netix.dl.sourceforge.net/project/equalizerapo/1.4.2/EqualizerAPO-x64-1.4.2.exe?spc=1',
    'https://downloads.sourceforge.net/project/equalizerapo/1.4.2/EqualizerAPO-x64-1.4.2.exe'
)
Get-VerifiedAsset $apoSource 'BACD5C78BE71F3AAAB010684AB39F0E5C1BBB45FCD75CBB92C103A145A731DC4' @(
    'https://deac-riga.dl.sourceforge.net/project/equalizerapo/1.4.2/EqualizerAPO-src-1.4.2.zip?spc=2',
    'https://downloads.sourceforge.net/project/equalizerapo/1.4.2/EqualizerAPO-src-1.4.2.zip'
)
Get-VerifiedAsset $fftwSource '56C932549852CDDCFAFDAB3820B0200C7742675BE92179E59E6215B340E26467' @(
    'https://www.fftw.org/fftw-3.3.10.tar.gz',
    'https://fftw.org/pub/fftw/fftw-3.3.10.tar.gz'
)
Get-VerifiedAsset $sndFileSource '3799CA9924D3125038880367BF1468E53A1B7E3686A934F098B7E1D286CDB80E' @(
    'https://github.com/libsndfile/libsndfile/releases/download/1.2.2/libsndfile-1.2.2.tar.xz'
)

# The official Windows libsndfile binary statically links its codec dependencies.
# Versions and hashes follow the vcpkg ports in use at the 1.2.2 release.
$codecSources = @(
    @{ File = 'libogg-1.3.5.tar.gz'; Hash = 'E4D798621BB04A62DCB831E58A444357635AB3BCB9EFBDFFA009CB0BE1CAFB5E72BF71CBCAD5305AA5268A92076A03A7E564A19C0C8D54B93A05D9B03AD2DA6B'
       Urls = @('https://github.com/xiph/ogg/releases/download/v1.3.5/libogg-1.3.5.tar.gz', 'https://downloads.xiph.org/releases/ogg/libogg-1.3.5.tar.gz') }
    @{ File = 'mpg123-1.31.3.tar.bz2'; Hash = '5DD550E06F5D0D432CAC1B7E546215E56378B44588C1A98031498473211E08BC4228DE45BE41F7BA764F7F6C0EB752A6501235BCC3712C9A8D8852AE3C607D98'
       Urls = @('https://www.mpg123.de/download/mpg123-1.31.3.tar.bz2', 'https://netix.dl.sourceforge.net/project/mpg123/mpg123/1.31.3/mpg123-1.31.3.tar.bz2', 'https://master.dl.sourceforge.net/project/mpg123/mpg123/1.31.3/mpg123-1.31.3.tar.bz2?via=spc') }
    @{ File = 'flac-1.4.2.tar.gz'; Hash = '1B4992024DFFE83916F0DA8726F73BF932A52D8C3346C35AB1EE81B82D68FF01FAA8C477AA29D7099A09611664DEE723DB5BE3087F709218C33E564F77810013'
       Urls = @('https://codeload.github.com/xiph/flac/tar.gz/refs/tags/1.4.2', 'https://github.com/xiph/flac/archive/refs/tags/1.4.2.tar.gz') }
    @{ File = 'vorbis-v1.3.7.tar.gz'; Hash = 'BFB6F5DBFD49ED38B2B08B3667C06D02E68F649068A050F21A3CC7E1E56B27AFD546AAA3199C4F6448F03F6E66A82F9A9DC2241C826D3D1D4ACBD38339B9E9FB'
       Urls = @('https://codeload.github.com/xiph/vorbis/tar.gz/refs/tags/v1.3.7') }
    @{ File = 'opus-v1.4.tar.gz'; Hash = '86DF35CD62EBF3551B2739EFFB8F818D635656D91D386D7D600A424A92C4C0D6BFBC3986F1EC6CF4950910AC87B28DC9640B9DF3B9A6A5A75EB37AE71782B72E'
       Urls = @('https://codeload.github.com/xiph/opus/tar.gz/refs/tags/v1.4', 'https://github.com/xiph/opus/archive/refs/tags/v1.4.tar.gz') }
    @{ File = 'lame-3.100.tar.gz'; Hash = '0844B9EADB4AACF8000444621451277DE365041CC1D97B7F7A589DA0B7A23899310AFD4E4D81114B9912AA97832621D20588034715573D417B2923948C08634B'
       Urls = @('https://netix.dl.sourceforge.net/project/lame/lame/3.100/lame-3.100.tar.gz', 'https://downloads.sourceforge.net/project/lame/lame/3.100/lame-3.100.tar.gz') }
)
$codecPaths = foreach ($codec in $codecSources) {
    $archivePath = Join-Path $upstream $codec.File
    Get-VerifiedAsset $archivePath $codec.Hash $codec.Urls -Algorithm SHA512
    $archivePath
}

& $sevenZip x $apoInstaller "-o$payload" -y -bso0 EqualizerAPO.dll fftw3f.dll sndfile.dll
if ($LASTEXITCODE -ne 0) { throw 'Could not extract the Equalizer APO binaries.' }
$apoBinary = Get-Item -LiteralPath (Join-Path $payload 'EqualizerAPO.dll')
if ($apoBinary.VersionInfo.FileVersion -ne '1.4.2.0') { throw 'Unexpected Equalizer APO file version.' }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$apoSourceOnly = Join-Path $upstream 'EqualizerAPO-1.4.2-source-only.zip'
if (Test-Path -LiteralPath $apoSourceOnly) { Remove-Item -LiteralPath $apoSourceOnly -Force }
$archive = [IO.Compression.ZipFile]::OpenRead($apoSource)
try {
    [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('License.txt'), $apoLicense, $true)
    # The upstream source ZIP also includes prebuilt Qt, Visual C++ and other tool binaries.
    $sourceOnly = [IO.Compression.ZipFile]::Open($apoSourceOnly, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entry in $archive.Entries) {
            if (!$entry.Name -or $entry.Name -match '\.(dll|exe|lib|obj|exp|pdb|ilk|a|so|msi|o)$') { continue }
            $destinationEntry = $sourceOnly.CreateEntry($entry.FullName)
            $entryStream = $entry.Open()
            try {
                $output = $destinationEntry.Open()
                try { $entryStream.CopyTo($output) } finally { $output.Dispose() }
            } finally { $entryStream.Dispose() }
        }
    } finally { $sourceOnly.Dispose() }
} finally {
    $archive.Dispose()
}

function Copy-TarLicense([string]$Archive, [string]$Entry, [string]$Destination) {
    $license = & tar.exe -xOf $Archive $Entry
    if ($LASTEXITCODE -ne 0 -or !$license) { throw "Missing license: $Entry" }
    [IO.File]::WriteAllLines($Destination, [string[]]$license)
}

Copy-TarLicense $fftwSource 'fftw-3.3.10/COPYING' $fftwLicense
Copy-TarLicense $sndFileSource 'libsndfile-1.2.2/COPYING' $sndFileLicense
foreach ($codecPath in $codecPaths) {
    $archiveEntries = & tar.exe -tf $codecPath
    if ($LASTEXITCODE -ne 0) { throw "Could not list codec source archive: $codecPath" }
    $licenses = @($archiveEntries | Where-Object { $_ -match '^[^/]+/(COPYING|COPYING\.[^/]+|LICENSE(?:\.[^/]+)?)$' })
    if (!$licenses) { throw "Missing codec license: $codecPath" }
    foreach ($entry in $licenses) {
        $notice = & tar.exe -xOf $codecPath $entry
        if ($LASTEXITCODE -ne 0 -or !$notice) { throw "Could not read codec license: $entry" }
        Add-Content -LiteralPath $sndFileLicense -Value (@('', "----- $entry -----") + @($notice))
    }
}

$setupScript = Join-Path $PSScriptRoot 'Setup.iss'
& $CompilerPath "--define=ApoPayloadDir=$payload" "--define=ApoLicenseFile=$apoLicense" `
    "--define=FftwLicenseFile=$fftwLicense" "--define=SndFileLicenseFile=$sndFileLicense" `
    "--output-dir=$setupOutput" $setupScript
if ($LASTEXITCODE -ne 0) { throw 'Equalizer APO setup compilation failed.' }

$sourceBundle = Join-Path $ReleaseDirectory 'EqualizerAPO-1.4.2-corresponding-source.zip'
$sourceFiles = @(
    $apoSourceOnly, $fftwSource, $sndFileSource, $setupScript, $PSCommandPath,
    (Join-Path $PSScriptRoot 'default-config.txt'), (Join-Path $PSScriptRoot 'SOURCE.md'),
    $apoLicense, $fftwLicense, $sndFileLicense
) + @($codecPaths)
Compress-Archive -LiteralPath $sourceFiles -DestinationPath $sourceBundle -CompressionLevel NoCompression -Force
