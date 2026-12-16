#Requires -Version 5.1
<#
.SYNOPSIS
Download a verified portable SkyGuide release for the current Windows user.
Use -NoStart to unpack only. -Archive and -ChecksumFile use a local release pair.
#>
[CmdletBinding(DefaultParameterSetName='Latest')]
param(
    [Parameter(Mandatory, ParameterSetName='Local')][string]$Archive,
    [Parameter(Mandatory, ParameterSetName='Local')][string]$ChecksumFile,
    [string]$Destination,
    [switch]$NoStart
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if ($env:OS -ne 'Windows_NT' -or -not [Environment]::Is64BitOperatingSystem -or
        [Environment]::OSVersion.Version.Build -lt 19041) {
    throw 'SkyGuide requires Windows 10 2004 or later on x64.'
}
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$package = 'SkyGuide-win-x64.zip'
$repo = 'wind127/SkyGuide'
$root = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\SkyGuide'
$releaseDigest = $null
$download = $null
if ($PSCmdlet.ParameterSetName -eq 'Latest') {
    # Resolve "latest" only once. Both assets must come from the same release.
    $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/releases/latest" -UseBasicParsing
    $tag = $release.tag_name
    if ($tag -cnotmatch '^v[0-9]+\.[0-9]+\.[0-9]+$' -or $release.draft -or $release.prerelease) {
        throw 'No stable SkyGuide release found.'
    }
    $asset = @($release.assets | Where-Object { $_.name -ceq $package })
    if ($asset.Count -ne 1 -or $asset[0].state -ne 'uploaded') { throw 'Release archive is missing.' }
    $releaseDigest = $asset[0].digest
    $uri = "https://github.com/$repo/releases/download/$tag"
    $cache = Join-Path $root "downloads\$tag"
    $null = New-Item -ItemType Directory -Path $cache -Force
    $Archive = Join-Path $cache $package
    $content = (Invoke-WebRequest -Uri "$uri/SHA256SUMS" -UseBasicParsing).Content
    $sums = if ($content -is [byte[]]) { [Text.Encoding]::ASCII.GetString($content) } else { [string]$content }
    if (-not (Test-Path -LiteralPath $Archive)) {
        $download = Join-Path $cache ([IO.Path]::GetRandomFileName())
        Invoke-WebRequest -Uri "$uri/$package" -OutFile $download -UseBasicParsing
        $Archive = $download
    }
} else {
    $Archive = (Resolve-Path -LiteralPath $Archive).Path
    $sums = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $ChecksumFile).Path)
}

if ($sums.Trim() -cnotmatch '^([a-fA-F0-9]{64})[ \t]+\*?SkyGuide-win-x64\.zip$') {
    throw 'Expected one SHA256SUMS entry for SkyGuide-win-x64.zip.'
}
$digest = $Matches[1].ToLowerInvariant()
if ($releaseDigest -and $releaseDigest -ne "sha256:$digest") { throw 'GitHub and SHA256SUMS disagree.' }
if (-not $Destination) { $Destination = Join-Path $root $digest.Substring(0, 16) }
$Destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
$stream = [IO.File]::OpenRead($Archive)
try {
    if ((Get-FileHash -InputStream $stream -Algorithm SHA256).Hash -ne $digest) {
        throw "SHA-256 mismatch. Nothing was installed. Check the archive at $Archive"
    }
    $stream.Position = 0
    $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read, $true)
    try {
        $entries = @{}
        $bytes = 0L
        foreach ($entry in $zip.Entries) {
            $name = $entry.FullName.Replace('\', '/')
            if ($name -cnotmatch '^(SkyGuide\.exe|models/ocr/(det|rec)\.onnx|LICENSE|[A-Z_-]+\.(md|txt)|licenses/[a-zA-Z0-9_.-]+\.(md|txt)|docs/USER_GUIDE\.md|docs/assets/(practice\.gif|start\.png))$' -or
                    $entries.ContainsKey($name) -or $bytes + $entry.Length -gt 512MB) {
                throw 'Unexpected archive entry. Nothing was installed.'
            }
            $bytes += $entry.Length
            $entries[$name] = $entry
        }
        foreach ($required in 'SkyGuide.exe','models/ocr/det.onnx','models/ocr/rec.onnx') {
            if (-not $entries.ContainsKey($required) -or $entries[$required].Length -eq 0) {
                throw "Incomplete release. Missing $required"
            }
        }
        $reuse = Test-Path -LiteralPath $Destination
        if ($reuse) {
            # Never overwrite an old install or start an executable from a modified folder.
            $files = @(Get-ChildItem -LiteralPath $Destination -Recurse -Force -File)
            if ($files.Count -ne $entries.Count) { throw 'Destination has other contents. Choose a new folder.' }
        } else {
            $null = [IO.Directory]::CreateDirectory($Destination)
        }
        foreach ($name in $entries.Keys) {
            $entry = $entries[$name]
            $path = Join-Path $Destination $name
            if (-not $reuse) {
                $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $path, $false)
            }
            $raw = $entry.Open()
            try {
                if ((Get-FileHash -LiteralPath $path).Hash -ne (Get-FileHash -InputStream $raw).Hash) {
                    throw 'Installed files differ from the verified archive. Choose a new folder.'
                }
            } finally { $raw.Dispose() }
        }
    } finally { $zip.Dispose() }
} finally { $stream.Dispose() }
if ($PSCmdlet.ParameterSetName -eq 'Latest' -and $download) {
    [IO.File]::Move($download, (Join-Path $cache $package))
}
$app = Join-Path $Destination 'SkyGuide.exe'
if (-not $NoStart) { Start-Process -FilePath $app -WorkingDirectory $Destination }
Write-Output $app
