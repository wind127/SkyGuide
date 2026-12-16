#Requires -Version 5.1
[CmdletBinding()]
param([string]$Output)
$ErrorActionPreference = 'Stop'
if (-not $Output) { $Output = Join-Path $PSScriptRoot '../artifacts/install-test' }
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$root = Join-Path $Output ([Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $root
$zip = Join-Path $root 'SkyGuide-win-x64.zip'
$manifest = Join-Path $root 'SHA256SUMS'
$install = Join-Path $PSScriptRoot 'Install.ps1'

function New-SkyGuideFixture([string]$File, [string[]]$Names) {
    $archive = [IO.Compression.ZipFile]::Open($File, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($name in $Names) {
            $writer = [IO.StreamWriter]::new($archive.CreateEntry($name).Open())
            try { $writer.Write('inert test data') } finally { $writer.Dispose() }
        }
    } finally { $archive.Dispose() }
    $sha = (Get-FileHash -LiteralPath $File).Hash
    [IO.File]::WriteAllText($manifest, "$sha  SkyGuide-win-x64.zip")
}

function Assert-SkyGuideRejects([string]$File, [string]$To, [string]$Reason) {
    try { $null = & $install -Archive $File -ChecksumFile $manifest -Destination $To -NoStart }
    catch {
        if ($_.Exception.Message -notlike "*$Reason*") { throw }
        Write-Output "Rejected as expected - $Reason"
        return
    }
    throw "Installer unexpectedly accepted $File"
}

$names = @('SkyGuide.exe','models/ocr/det.onnx','models/ocr/rec.onnx','START-HERE.txt')
New-SkyGuideFixture $zip $names
$target = Join-Path $root ('Folder ' + [char]0x4E2D + [char]0x6587)
foreach ($attempt in 1,2) {
    $app = & $install -Archive $zip -ChecksumFile $manifest -Destination $target -NoStart
    if ([IO.File]::ReadAllText($app) -ne 'inert test data') { throw "Unexpected extraction $attempt." }
}
[IO.File]::WriteAllText($app, 'user change')
Assert-SkyGuideRejects $zip $target 'differ'
if ([IO.File]::ReadAllText($app) -ne 'user change') { throw 'Unexpected overwrite.' }
[IO.File]::WriteAllText($manifest, ('0' * 64 + '  SkyGuide-win-x64.zip'))
$invalid = Join-Path $root 'invalid'
Assert-SkyGuideRejects $zip $invalid 'SHA-256 mismatch'
foreach ($item in '../outside.txt','SKYGUIDE.EXE','plugin.dll','docs/..\evil.exe','model:ads') {
    $fixture = Join-Path $root ([IO.Path]::GetRandomFileName())
    New-SkyGuideFixture $fixture ($names + $item)
    Assert-SkyGuideRejects $fixture $invalid 'Unexpected archive entry'
}
if (Test-Path -LiteralPath $invalid) { throw 'Invalid input created an installation.' }
Write-Output 'Install checks passed. All archives contained only text. No process started.'
