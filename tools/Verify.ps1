#Requires -Version 5.1
[CmdletBinding()]
param(
    [switch]$Full,
    [string]$VoicePath,
    [string]$Output
)
$ErrorActionPreference = 'Stop'
if (-not $Output) { $Output = Join-Path $PSScriptRoot '../artifacts/eval' }

function Invoke-SkyGuideDotNet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments[0]) failed, exit code $LASTEXITCODE" }
}

if ($VoicePath) { $VoicePath = (Resolve-Path -LiteralPath $VoicePath).Path }
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
Push-Location (Join-Path $PSScriptRoot '..')
try {
    if ($Full) { & (Join-Path $PSScriptRoot 'Get-Ocr.ps1') }
    Invoke-SkyGuideDotNet @('restore', 'SkyGuide.slnx', '--locked-mode', '-m:1')
    Invoke-SkyGuideDotNet @('build', 'SkyGuide.slnx', '-c', 'Release', '--no-restore', '-m:1')
    Invoke-SkyGuideDotNet @('test', 'tests/SkyGuide.Tests', '-c', 'Release', '--no-build')
    if ($Full) {
        & (Join-Path $PSScriptRoot 'Test-Install.ps1')
        $evaluation = @('run', '--project', 'tests/SkyGuide.Eval', '-c', 'Release', '--no-build',
            '--', '--suite', 'all', '--strict', '--out', $Output)
        if ($VoicePath) { $evaluation += @('--voice-path', $VoicePath) }
        Invoke-SkyGuideDotNet $evaluation
        Write-Output "Report: $(Join-Path $Output 'summary.md')"
    }
} finally { Pop-Location }
