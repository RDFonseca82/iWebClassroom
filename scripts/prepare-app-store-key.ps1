[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateScript({ Test-Path -LiteralPath $_ -PathType Leaf })]
    [string]$PrivateKeyPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$resolved = (Resolve-Path -LiteralPath $PrivateKeyPath).Path
if ([IO.Path]::GetExtension($resolved) -ne '.p8') {
    throw 'Selecione a chave privada AuthKey_XXXXXXXXXX.p8 descarregada do App Store Connect.'
}

$content = Get-Content -LiteralPath $resolved -Raw
if (-not $content.Contains('BEGIN PRIVATE KEY', [StringComparison]::Ordinal)) {
    throw 'O ficheiro selecionado não parece ser uma chave privada App Store Connect válida.'
}

$base64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($resolved))
Set-Clipboard -Value $base64
Write-Host 'Chave convertida para Base64 e copiada para a área de transferência.'
Write-Host 'Cole-a no secret APP_STORE_CONNECT_PRIVATE_KEY_BASE64 e não a envie por email ou chat.'
