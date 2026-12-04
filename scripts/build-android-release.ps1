param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+(?:\.\d+)?$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$requiredVariables = @(
    'ANDROID_KEYSTORE_PATH',
    'ANDROID_KEYSTORE_PASSWORD',
    'ANDROID_KEY_ALIAS',
    'ANDROID_KEY_PASSWORD'
)
foreach ($name in $requiredVariables) {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) {
        throw "The environment variable $name is required for a signed Android release."
    }
}

$parts = $Version.Split('.') | ForEach-Object { [int]$_ }
$versionCode = ($parts[0] * 1000000) + ($parts[1] * 10000) + ($parts[2] * 100) +
    $(if ($parts.Count -gt 3) { $parts[3] } else { 0 })
if ($versionCode -lt 1 -or $versionCode -gt 2100000000) {
    throw "The version '$Version' cannot be represented as an Android versionCode."
}

$projectPath = Join-Path $PSScriptRoot '..\android\iWebClassroom.Agent'
& gradle -p $projectPath :app:clean :app:assembleRelease "-PversionName=$Version" "-PversionCode=$versionCode"
if ($LASTEXITCODE -ne 0) {
    throw "The Android release build failed with exit code $LASTEXITCODE."
}

$sourceApk = Join-Path $projectPath 'app\build\outputs\apk\release\app-release.apk'
if (-not (Test-Path -LiteralPath $sourceApk)) {
    throw "The signed release APK was not created at '$sourceApk'."
}

$artifactDirectory = Join-Path $PSScriptRoot '..\artifacts'
New-Item -ItemType Directory -Path $artifactDirectory -Force | Out-Null
$fileName = "iWebClassroom-Android-Agent-$Version.apk"
$artifactPath = Join-Path $artifactDirectory $fileName
Copy-Item -LiteralPath $sourceApk -Destination $artifactPath -Force

$sha256 = (Get-FileHash -LiteralPath $artifactPath -Algorithm SHA256).Hash.ToLowerInvariant()
$manifest = [ordered]@{
    component = 'android-agent'
    channel = 'stable'
    version = $Version
    versionCode = $versionCode
    downloadUrl = "https://github.com/RDFonseca82/iWebClassroom/releases/download/v$Version/$fileName"
    sha256 = $sha256
    mandatory = $false
    publishedAtUtc = [DateTimeOffset]::UtcNow.ToString('O')
}
$manifestPath = Join-Path $artifactDirectory 'android-stable.json'
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $manifestPath -Encoding utf8NoBOM

Write-Host "Created $artifactPath"
Write-Host "SHA-256: $sha256"
