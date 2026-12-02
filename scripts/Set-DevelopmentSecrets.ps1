#requires -Version 5.1
$ErrorActionPreference = 'Stop'

$projectPath = Join-Path $PSScriptRoot '..\src\KSEMatch.Web'
$certificateFolder = Join-Path $env:LOCALAPPDATA 'KSEMatch\dev-secrets'
$certificate = (Get-Content (Join-Path $certificateFolder 'ksematch-session.crt.pem.base64') -Raw).Trim()
$privateKey = (Get-Content (Join-Path $certificateFolder 'ksematch-session.key.pem.base64') -Raw).Trim()

Write-Host 'Enter DEVELOPMENT values only. Paste answers when each prompt appears.'
$connection = Read-Host 'DEV connection string (starts with Host=; input is hidden)' -AsSecureString
$password = Read-Host 'DEV certificate password (input is hidden)' -AsSecureString
$workspace = Read-Host 'Slack workspace URL (https://YOUR-WORKSPACE.slack.com)'

try {
    $connectionText = [System.Net.NetworkCredential]::new('', $connection).Password.Trim()
    if (-not $connectionText.StartsWith('Host=', [System.StringComparison]::OrdinalIgnoreCase)) {
        throw 'Use the Npgsql connection string starting with Host=, without surrounding quotation marks.'
    }
    if ($password.Length -eq 0) { throw 'Certificate password cannot be empty.' }

    $settings = @{
        'ConnectionStrings:KSEMatch' = $connectionText
        'DataProtection:CertificatePemBase64' = $certificate
        'DataProtection:PrivateKeyPemBase64' = $privateKey
        'DataProtection:CertificatePassword' = [System.Net.NetworkCredential]::new('', $password).Password
        'EventFlow:SlackWorkspaceUrl' = $workspace.Trim()
    }

    $settings | ConvertTo-Json | dotnet user-secrets set --project $projectPath
    if ($LASTEXITCODE -ne 0) { throw 'Saving development secrets failed.' }
    Write-Host 'Development settings saved. Existing unrelated secrets are preserved.'
} finally {
    $settings = $null
    $connectionText = $null
    if ($connection) { $connection.Dispose() }
    if ($password) { $password.Dispose() }
}
