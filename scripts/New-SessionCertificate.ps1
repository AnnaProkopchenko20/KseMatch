#requires -Version 7.4
param([Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
# A tiny typed bridge keeps Span-based .NET APIs usable from older PowerShell 7 binders.
if (-not ('KseMatchCertificateEncoding' -as [type])) {
    Add-Type -TypeDefinition @'
using System.Security.Cryptography;
public static class KseMatchCertificateEncoding
{
    public static string ExportEncryptedKey(RSA key, string password) =>
        key.ExportEncryptedPkcs8PrivateKeyPem(password,
            new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 200000));
}
'@
}
$destination = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($destination) | Out-Null
$certPath = Join-Path $destination 'ksematch-session.crt.pem'
$keyPath = Join-Path $destination 'ksematch-session.key.pem'
$certBase64Path = $certPath + '.base64'
$keyBase64Path = $keyPath + '.base64'
if ((Get-ChildItem -LiteralPath $destination -Filter 'ksematch-session.*').Count -gt 0) {
    throw 'Certificate files already exist. Reuse them; do not replace the certificate on redeployment.'
}
$secret = Read-Host 'Choose a strong certificate password (save it in your password manager)' -AsSecureString
if ($secret.Length -lt 12) { throw 'Use a certificate password of at least 12 characters.' }
$password = [System.Net.NetworkCredential]::new('', $secret).Password
$rsa = [Security.Cryptography.RSA]::Create(3072)
try {
    $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new(
        'CN=KSEMatch session key protection', $rsa, [Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $certificate = $request.CreateSelfSigned([DateTimeOffset]::UtcNow.AddMinutes(-5), [DateTimeOffset]::UtcNow.AddYears(2))
    try {
        $certPem = $certificate.ExportCertificatePem()
        $keyPem = [KseMatchCertificateEncoding]::ExportEncryptedKey($rsa, $password)
        [IO.File]::WriteAllText($certPath, $certPem)
        [IO.File]::WriteAllText($keyPath, $keyPem)
        [IO.File]::WriteAllText($certBase64Path, [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($certPem)))
        [IO.File]::WriteAllText($keyBase64Path, [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($keyPem)))
    } finally { $certificate.Dispose() }
} finally { $rsa.Dispose(); $password = $null }
Write-Output "Created certificate, encrypted private key and their base64 files in $destination. Keep the private key and password securely backed up outside Git."
Write-Output 'Use different certificates for development and production. This is separate from your HTTPS development certificate.'
