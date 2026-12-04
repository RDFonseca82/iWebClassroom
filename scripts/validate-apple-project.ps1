[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$appleRoot = Join-Path $repositoryRoot 'src/iWebClassroom.Apple'
$requiredFiles = @(
    'project.yml',
    'ExportOptions-AppStore.plist',
    'Sources/iPadOS/iWebClassroomApp.swift',
    'Sources/iPadOS/Info.plist',
    'Sources/iPadOS/iWebClassroom-iPadOS.entitlements',
    'Sources/macOS/iWebClassroomApp.swift',
    'Sources/macOS/Info.plist',
    'Sources/macOS/iWebClassroom-macOS.entitlements',
    'Sources/BroadcastUploadExtension/SampleHandler.swift',
    'Sources/BroadcastUploadExtension/Info.plist',
    'Sources/BroadcastUploadExtension/iWebClassroom-Broadcast.entitlements'
)

foreach ($relativePath in $requiredFiles) {
    $path = Join-Path $appleRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Ficheiro Apple obrigatório em falta: $relativePath"
    }
}

$projectDefinition = Get-Content -LiteralPath (Join-Path $appleRoot 'project.yml') -Raw
foreach ($target in @('iWebClassroom-iPadOS', 'iWebClassroom-macOS', 'iWebClassroom-Broadcast')) {
    if (-not $projectDefinition.Contains($target, [StringComparison]::Ordinal)) {
        throw "Target em falta no project.yml: $target"
    }
}

$xmlFiles = Get-ChildItem -LiteralPath $appleRoot -Recurse -File |
    Where-Object { $_.Extension -in @('.plist', '.entitlements') }
foreach ($file in $xmlFiles) {
    [xml](Get-Content -LiteralPath $file.FullName -Raw) | Out-Null
}

$forbiddenFiles = Get-ChildItem -LiteralPath $repositoryRoot -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -in @('.p8', '.p12', '.mobileprovision', '.provisionprofile') }
if ($forbiddenFiles) {
    $relativeNames = $forbiddenFiles.FullName | ForEach-Object {
        [IO.Path]::GetRelativePath($repositoryRoot, $_)
    }
    throw "Foram encontrados segredos Apple no repositório: $($relativeNames -join ', ')"
}

Write-Host "Projeto Apple validado: $($requiredFiles.Count) ficheiros obrigatórios e $($xmlFiles.Count) ficheiros XML."
Write-Host 'A compilação Swift deve ser executada pelo workflow Apple build num runner macOS.'
