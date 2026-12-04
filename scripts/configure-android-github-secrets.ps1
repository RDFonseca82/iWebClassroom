param(
    [Parameter(Mandatory = $true)]
    [string]$GitHubCliPath,
    [string]$Repository = 'RDFonseca82/iWebClassroom'
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$secretDirectory = Join-Path $repositoryRoot '.release-secrets'
$metadataPath = Join-Path $secretDirectory 'android-signing.dpapi.json'

if (-not (Test-Path -LiteralPath $metadataPath)) {
    throw "Android signing metadata was not found at '$metadataPath'."
}

$metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
$keyStorePath = Join-Path $secretDirectory $metadata.key_store
if (-not (Test-Path -LiteralPath $keyStorePath)) {
    throw "Android signing key was not found at '$keyStorePath'."
}

$securePassword = $metadata.protected_password | ConvertTo-SecureString
$passwordPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
$password = $null
$keyStoreBase64 = $null

try {
    $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($passwordPointer)
    $keyStoreBase64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($keyStorePath))

    $secrets = [ordered]@{
        ANDROID_SIGNING_KEY_BASE64 = $keyStoreBase64
        ANDROID_KEYSTORE_PASSWORD = $password
        ANDROID_KEY_ALIAS = [string]$metadata.alias
        ANDROID_KEY_PASSWORD = $password
    }

    foreach ($entry in $secrets.GetEnumerator()) {
        $entry.Value | & $GitHubCliPath secret set $entry.Key --repo $Repository
        if ($LASTEXITCODE -ne 0) {
            throw "Could not configure GitHub Actions secret '$($entry.Key)'."
        }
    }
}
finally {
    if ($passwordPointer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($passwordPointer)
    }
    $password = $null
    $keyStoreBase64 = $null
}

Write-Host "Android signing secrets configured for $Repository."
