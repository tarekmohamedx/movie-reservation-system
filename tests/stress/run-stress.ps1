<#
.SYNOPSIS
    Sprint 15 stress runner. Builds the API and harness, starts an isolated API
    instance against LocalDB database MovieReservationSystemStress, runs the
    concurrency scenarios, then the expired-hold race. The developer's normal
    MovieReservationSystem database is never touched.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tests\stress\run-stress.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tests\stress\run-stress.ps1 -Users 100 -Port 5055
#>
[CmdletBinding()]
param(
    [int]$Users = 50,
    [int]$Port = 5055,
    [switch]$KeepDatabase
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$stressDir      = $PSScriptRoot
$repoRoot       = Split-Path -Parent (Split-Path -Parent $stressDir)
$apiProject     = Join-Path $repoRoot 'src\MovieReservationSystem.Api\MovieReservationSystem.Api.csproj'
$harnessProject = Join-Path $repoRoot 'tests\StressHarness\StressHarness.csproj'
$harnessDll     = Join-Path $repoRoot 'tests\StressHarness\bin\Debug\net10.0\StressHarness.dll'
$apiBuild       = Join-Path $stressDir 'api-build'
$logsDir        = Join-Path $stressDir 'logs'
$resultsPath    = Join-Path $stressDir 'results.json'
$scenario3Path  = Join-Path $stressDir 'scenario3.json'
$apiLog         = Join-Path $logsDir 'api.log'
$apiErrLog      = Join-Path $logsDir 'api.err.log'

$dbName         = 'MovieReservationSystemStress'
$masterConn     = 'Server=(localdb)\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=60;'
$stressConn     = "Server=(localdb)\MSSQLLocalDB;Database=$dbName;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=60;"
$baseUrl        = "http://localhost:$Port"
$webhookSecret  = 'DEV_ONLY_CHANGE_ME_gateway_webhook_secret'

New-Item -ItemType Directory -Force -Path $logsDir | Out-Null
Remove-Item $resultsPath, $scenario3Path -Force -ErrorAction SilentlyContinue

Add-Type -AssemblyName System.Data

function Invoke-Sql {
    param([string]$ConnectionString, [string]$Sql)
    $connection = New-Object System.Data.SqlClient.SqlConnection -ArgumentList $ConnectionString
    try {
        $connection.Open()
        $command = $connection.CreateCommand()
        $command.CommandText = $Sql
        $command.CommandTimeout = 120
        return $command.ExecuteScalar()
    }
    finally {
        $connection.Dispose()
    }
}

if (-not $KeepDatabase) {
    Write-Host "[runner] dropping $dbName for a clean run"
    Invoke-Sql -ConnectionString $masterConn -Sql "IF DB_ID('$dbName') IS NOT NULL BEGIN ALTER DATABASE [$dbName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$dbName]; END" | Out-Null
}

Write-Host '[runner] building API'
& dotnet build $apiProject -c Release -o $apiBuild -v q
if ($LASTEXITCODE -ne 0) { throw "API build failed ($LASTEXITCODE)." }

Write-Host '[runner] building stress harness'
& dotnet build $harnessProject -c Debug -v q
if ($LASTEXITCODE -ne 0) { throw "Harness build failed ($LASTEXITCODE)." }

$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ASPNETCORE_URLS = $baseUrl
$env:ConnectionStrings__DefaultConnection = $stressConn
$env:Cors__AllowedOrigins = 'http://localhost:5173'
$env:PaymentGateway__WebhookSecret = $webhookSecret

$api = Start-Process -FilePath 'dotnet' `
    -ArgumentList @((Join-Path $apiBuild 'MovieReservationSystem.Api.dll')) `
    -WorkingDirectory $apiBuild `
    -RedirectStandardOutput $apiLog `
    -RedirectStandardError $apiErrLog `
    -PassThru

Remove-Item Env:ASPNETCORE_ENVIRONMENT, Env:ASPNETCORE_URLS, Env:ConnectionStrings__DefaultConnection, Env:Cors__AllowedOrigins, Env:PaymentGateway__WebhookSecret -ErrorAction SilentlyContinue

try {
    Write-Host "[runner] waiting for $baseUrl/health (pid $($api.Id))"
    $healthy = $false
    for ($i = 0; $i -lt 120; $i++) {
        Start-Sleep -Milliseconds 500
        $code = & curl.exe -s -o NUL -w '%{http_code}' "$baseUrl/health"
        if ($code -eq '200') { $healthy = $true; break }
    }
    if (-not $healthy) {
        Get-Content $apiErrLog -Tail 40 -ErrorAction SilentlyContinue
        Get-Content $apiLog -Tail 40 -ErrorAction SilentlyContinue
        throw 'API did not become healthy.'
    }
    Write-Host '[runner] API healthy'

    Write-Host "[runner] running concurrency harness (users=$Users)"
    & dotnet $harnessDll --base $baseUrl --users $Users --secret $webhookSecret --out $resultsPath
    if ($LASTEXITCODE -ne 0) { throw "Harness failed ($LASTEXITCODE)." }

    Write-Host '[runner] running expired-hold scenario'
    & (Join-Path $stressDir 'expired-hold.ps1') `
        -BaseUrl $baseUrl `
        -ConnectionString $stressConn `
        -ResultsPath $resultsPath `
        -OutPath $scenario3Path `
        -WebhookSecret $webhookSecret
    if ($LASTEXITCODE -ne 0) { throw "Expired-hold scenario failed ($LASTEXITCODE)." }

    Write-Host ''
    Write-Host '[runner] done'
    Write-Host "  results:   $resultsPath"
    Write-Host "  scenario3: $scenario3Path"
    Write-Host "  api log:   $apiLog"
}
finally {
    if ($api -and -not $api.HasExited) {
        Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
        $api.WaitForExit(5000) | Out-Null
    }
}
