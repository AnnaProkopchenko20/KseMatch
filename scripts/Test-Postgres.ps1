$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$secret = Read-Host 'Paste the DEVELOPMENT owner Npgsql connection string (test creates its own temporary database)' -AsSecureString
$previous = $env:KSEMATCH_TEST_POSTGRES
try {
    $env:KSEMATCH_TEST_POSTGRES = [System.Net.NetworkCredential]::new('', $secret).Password
    dotnet test (Join-Path $root 'tests/KSEMatch.Web.IntegrationTests/KSEMatch.Web.IntegrationTests.csproj') -c Release --filter 'FullyQualifiedName~PostgresPersistenceTests'
    if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL verification failed. See the test output.' }
} finally { $env:KSEMATCH_TEST_POSTGRES = $previous }
