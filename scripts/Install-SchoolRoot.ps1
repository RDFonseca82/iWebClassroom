#Requires -RunAsAdministrator
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$CertificatePath,
    [Parameter(Mandatory)][ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$ExpectedSha256
)
$ErrorActionPreference = 'Stop'
# Verify the DER bytes against a digest obtained independently at the school server.
$bytes = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $CertificatePath).Path)
$sha = [Security.Cryptography.SHA256]::Create()
try { $hash = [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-', '') }
finally { $sha.Dispose() }
if ($hash -ne $ExpectedSha256) { throw 'Incorrect school CA checksum.' }
$cert = [Security.Cryptography.X509Certificates.X509Certificate2]::new($bytes)
$store = [Security.Cryptography.X509Certificates.X509Store]::new('Root','LocalMachine')
try {
    $ca = $cert.Extensions | Where-Object { $_.Oid.Value -eq '2.5.29.19' }
    if ($cert.HasPrivateKey -or !$ca.CertificateAuthority -or $cert.Subject -ne $cert.Issuer -or
        $cert.Subject -notlike '*iWebClassroom Local School CA*' -or
        $cert.NotAfter -le (Get-Date) -or $cert.NotBefore -gt (Get-Date)) { throw 'Invalid school root.' }
    $store.Open('ReadWrite')
    if (!$store.Certificates.Find('FindByThumbprint',$cert.Thumbprint,$false).Count) { $store.Add($cert) }
    if (!$store.Certificates.Find('FindByThumbprint',$cert.Thumbprint,$false).Count) { throw 'Install failed.' }
    Write-Output $cert.Thumbprint
} finally { $store.Close(); $cert.Dispose() }