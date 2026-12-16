#Requires -Version 5.1
[CmdletBinding()]
param([string]$Destination)
$ErrorActionPreference = 'Stop'
if (-not $Destination) { $Destination = Join-Path $PSScriptRoot '../.local/ocr' }
$root = 'https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/onnx/PP-OCRv4'
$models = @{
    det = 'D2A7720D45A54257208B1E13E36A8479894CB74155A5EFE29462512D42F49DA9'
    rec = '48FC40F24F6D2A207A2B1091D3437EB3CC3EB6B676DC3EF9C37384005483683B'
}
$null = New-Item -ItemType Directory -Force -Path $Destination
foreach ($part in 'det', 'rec') {
    $file = Join-Path $Destination "$part.onnx"
    if ((Test-Path -LiteralPath $file) -and (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -eq $models[$part]) {
        Write-Output "Verified $part.onnx"
        continue
    }
    $url = "$root/$part/ch_PP-OCRv4_${part}_mobile.onnx"
    $tmp = "$file.partial"
    & curl.exe --fail --show-error --location --retry 4 --max-time 300 --output $tmp $url
    if ($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash -ne $models[$part]) {
        throw "Download or SHA-256 verification failed for $part.onnx"
    }
    Move-Item -LiteralPath $tmp -Destination $file -Force
    Write-Output "Downloaded and verified $part.onnx"
}
