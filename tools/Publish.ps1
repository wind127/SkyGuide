#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$Output,
    [string]$VoicePath
)
$ErrorActionPreference = 'Stop'
if (-not $Output) { $Output = Join-Path $PSScriptRoot '../artifacts/release' }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if ($VoicePath) { $VoicePath = (Resolve-Path -LiteralPath $VoicePath).Path }

function Invoke-SkyGuideCheck([string]$Folder) {
    $options = @('--self-test', '--require-ocr-pack')
    if ($VoicePath) { $options += @('--voice-pack', ('"' + $VoicePath + '"')) }
    $app = Start-Process -FilePath (Join-Path $Folder 'SkyGuide.exe') -WorkingDirectory $Folder -ArgumentList $options -PassThru -WindowStyle Hidden
    if (-not $app.WaitForExit(120000)) { throw "Portable app self-test timed out." }
    if ($app.ExitCode -ne 0) { throw "Portable app self-test failed with exit code $($app.ExitCode)." }
}

Push-Location (Join-Path $PSScriptRoot '..')
try {
    & (Join-Path $PSScriptRoot 'Get-Ocr.ps1')
    $build = Join-Path $Output ('build-' + [Guid]::NewGuid().ToString('N').Substring(0, 10))
    $raw = Join-Path $build 'publish'
    $stage = Join-Path $build 'portable'
    $archive = Join-Path $build 'SkyGuide-win-x64.zip'
    $test = Join-Path $build 'extraction test'
    $null = New-Item -ItemType Directory -Path (Join-Path $stage 'models/ocr') -Force
    $null = New-Item -ItemType Directory -Path (Join-Path $stage 'docs/assets') -Force

    & dotnet publish src/SkyGuide.Desktop -c Release -r win-x64 --self-contained true -m:1 -o $raw `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

    # The public archive is built from an allowlist, never from the working tree or raw build directory.
    Copy-Item -LiteralPath (Join-Path $raw 'SkyGuide.exe') -Destination $stage
    foreach ($name in 'det.onnx', 'rec.onnx') {
        Copy-Item -LiteralPath (Join-Path $raw "models/ocr/$name") -Destination (Join-Path $stage 'models/ocr')
    }
    Copy-Item -LiteralPath 'LICENSE','THIRD_PARTY_NOTICES.md','SECURITY.md' -Destination $stage
    Copy-Item -LiteralPath 'licenses' -Recurse -Destination $stage
    Copy-Item -LiteralPath 'docs/PORTABLE.txt' -Destination (Join-Path $stage 'START-HERE.txt')
    Copy-Item -LiteralPath 'docs/USER_GUIDE.md' -Destination (Join-Path $stage 'docs')
    Copy-Item -LiteralPath 'docs/assets/start.png','docs/assets/practice.gif' -Destination (Join-Path $stage 'docs/assets')
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $archive, [IO.Compression.CompressionLevel]::Optimal, $false)
    $digest = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    $sums = Join-Path $build 'SHA256SUMS'
    [IO.File]::WriteAllText($sums, "$digest  SkyGuide-win-x64.zip" + [char]10, [Text.Encoding]::ASCII)
    $null = & (Join-Path $PSScriptRoot 'Install.ps1') -Archive $archive -ChecksumFile $sums -Destination $test -NoStart
    Invoke-SkyGuideCheck $test
    Copy-Item -LiteralPath $archive,$sums -Destination $Output -Force
    Write-Output "Verified ZIP: $(Join-Path $Output 'SkyGuide-win-x64.zip')"
    Write-Output "SHA256: $digest"
} finally { Pop-Location }
