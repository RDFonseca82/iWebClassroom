param(
    [string]$KeyToolPath = 'keytool'
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$secretDirectory = Join-Path $repositoryRoot '.release-secrets'
$keyStorePath = Join-Path $secretDirectory 'iwebclassroom-android-release.jks'
$metadataPath = Join-Path $secretDirectory 'android-signing.dpapi.json'

if (Test-Path -LiteralPath $keyStorePath) {
    throw "A signing key already exists at '$keyStorePath'. It will not be overwritten."
}

New-Item -ItemType Directory -Path $secretDirectory -Force | Out-Null
$passwordBytes = [Security.Cryptography.RandomNumberGenerator]::GetBytes(32)
$password = [Convert]::ToHexString($passwordBytes).ToLowerInvariant()
$alias = 'iwebclassroom-android'

try {
    $keyToolArguments = @(
        '-genkeypair', '-noprompt',
        '-keystore', $keyStorePath,
        '-storepass', $password,
        '-keypass', $password,
        '-alias', $alias,
        '-keyalg', 'RSA',
        '-keysize', '4096',
        '-validity', '10000',
        '-dname', 'CN=iWebClassroom Android, OU=Software Distribution, O=RDFonseca, C=PT'
    )
    & $KeyToolPath @keyToolArguments
    if ($LASTEXITCODE -ne 0) {
        throw "keytool failed with exit code $LASTEXITCODE."
    }

    $protectedPassword = ConvertTo-SecureString $password -AsPlainText -Force | ConvertFrom-SecureString
    [ordered]@{
        alias = $alias
        protected_password = $protectedPassword
        key_store = 'iwebclassroom-android-release.jks'
        created_at_utc = [DateTimeOffset]::UtcNow.ToString('O')
        protection = 'Windows DPAPI current user'
    } | ConvertTo-Json | Set-Content -LiteralPath $metadataPath -Encoding utf8NoBOM

    & $KeyToolPath -list -v -keystore $keyStorePath -storepass $password -alias $alias |
        Select-String 'SHA256:'
}
finally {
    if ($passwordBytes) {
        [Array]::Clear($passwordBytes, 0, $passwordBytes.Length)
    }
    $password = $null
}

Write-Host "Android signing key created in the ignored .release-secrets directory."
Write-Host "The password is protected with Windows DPAPI for the current user."
