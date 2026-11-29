<#
.SYNOPSIS
    Sprint 15 scenario 3: the expired-hold race. Creates two Pending reservations,
    backdates their ExpiresAt in the isolated stress database, then checks:
      (a) charging a stale hold returns 409 and releases the seats;
      (b) the PendingExpiryWorker expires an untouched hold within its poll window
          and releases the seats.

    Run through run-stress.ps1; it expects an already-running API on -BaseUrl.
#>
[CmdletBinding()]
param(
    [string]$BaseUrl = 'http://localhost:5055',
    [Parameter(Mandatory = $true)][string]$ConnectionString,
    [Parameter(Mandatory = $true)][string]$ResultsPath,
    [string]$OutPath = (Join-Path $PSScriptRoot 'scenario3.json'),
    [string]$WebhookSecret = 'DEV_ONLY_CHANGE_ME_gateway_webhook_secret'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Data

function Invoke-Sql {
    param([string]$Sql)
    $connection = New-Object System.Data.SqlClient.SqlConnection -ArgumentList $ConnectionString
    try {
        $connection.Open()
        $command = $connection.CreateCommand()
        $command.CommandText = $Sql
        $command.CommandTimeout = 60
        return $command.ExecuteScalar()
    }
    finally {
        $connection.Dispose()
    }
}

function Invoke-Api {
    param(
        [string]$Method,
        [string]$Path,
        [string]$Token,
        [object]$Body
    )

    $curlArgs = @('-s', '-o', '-', '-w', "`n%{http_code}", '-X', $Method, "$BaseUrl$Path")
    if ($Token) { $curlArgs += @('-H', "Authorization: Bearer $Token") }

    $tmp = $null
    if ($null -ne $Body) {
        $tmp = [System.IO.Path]::GetTempFileName()
        $json = if ($Body -is [string]) { $Body } else { $Body | ConvertTo-Json -Compress -Depth 10 }
        [System.IO.File]::WriteAllText($tmp, $json)
        $curlArgs += @('-H', 'Content-Type: application/json', '--data-binary', "@$tmp")
    }

    $raw = & curl.exe @curlArgs
    if ($tmp) { Remove-Item $tmp -Force -ErrorAction SilentlyContinue }

    if ($null -eq $raw) { return [pscustomobject]@{ Status = 0; Body = ''; Json = $null } }

    $lines = @($raw)
    $status = [int]($lines[-1])
    $body = ''
    if ($lines.Count -gt 1) { $body = (($lines[0..($lines.Count - 2)]) -join "`n").Trim() }

    $parsed = $null
    if ($body) {
        try { $parsed = $body | ConvertFrom-Json } catch { $parsed = $null }
    }
    return [pscustomobject]@{ Status = $status; Body = $body; Json = $parsed }
}

if (-not (Test-Path $ResultsPath)) {
    throw "Results file not found: $ResultsPath. Run the harness first."
}
$results = Get-Content $ResultsPath -Raw | ConvertFrom-Json
$showtimeId = $results.setup.showtime3
if (-not $showtimeId) { throw 'results.json has no setup.showtime3.' }

$login = Invoke-Api -Method POST -Path '/account/login' -Body @{ usernameOrEmail = 'stress1'; password = 'secret123' }
if ($login.Status -ne 200) { throw "Login failed: $($login.Status) $($login.Body)" }
$token = $login.Json.token

$seatResponse = Invoke-Api -Method GET -Path "/showtimes/$showtimeId/seats" -Token $token
if ($seatResponse.Status -ne 200) { throw "Seats failed: $($seatResponse.Status) $($seatResponse.Body)" }
$available = @($seatResponse.Json.seats | Where-Object { $_.isAvailable })
if ($available.Count -lt 2) { throw "Need 2 free seats, found $($available.Count)." }

function New-Hold {
    param([string]$SeatId)
    $response = Invoke-Api -Method POST -Path '/reservations' -Token $token -Body @{
        showtimeId = $showtimeId
        seatIds    = @($SeatId)
    }
    if ($response.Status -notin 200, 201) {
        throw "Reservation failed: $($response.Status) $($response.Body)"
    }
    return $response.Json
}

function Set-HoldExpired {
    param([string]$ReservationId)
    $sql = "UPDATE Reservations SET ExpiresAt = DATEADD(minute, -1, SYSUTCDATETIME()) WHERE Id = '$ReservationId'"
    Invoke-Sql -Sql $sql | Out-Null
}

function Get-SeatAvailable {
    param([string]$SeatId)
    $seats = Invoke-Api -Method GET -Path "/showtimes/$showtimeId/seats" -Token $token
    if ($seats.Status -ne 200) { throw "Seats failed: $($seats.Status) $($seats.Body)" }
    $seat = $seats.Json.seats | Where-Object { $_.seatId -eq $SeatId } | Select-Object -First 1
    return [bool]$seat.isAvailable
}

# ---------- (a) charge a stale hold ----------
$holdA = New-Hold -SeatId $available[0].seatId
Set-HoldExpired -ReservationId $holdA.id

$charge = Invoke-Api -Method POST -Path "/payments/$($holdA.id)/charge" -Token $token -Body @{
    idempotencyKey = 'stress-expired-charge'
    currency       = 'EGP'
}

$afterCharge = Invoke-Api -Method GET -Path "/reservations/$($holdA.id)" -Token $token
$statusAfterCharge = if ($afterCharge.Json) { [int]$afterCharge.Json.status } else { -1 }
$seatAvailableAfterCharge = Get-SeatAvailable -SeatId $available[0].seatId
$releasedA = [int](Invoke-Sql -Sql "SELECT COUNT(*) FROM ReservationSeats WHERE ReservationId = '$($holdA.id)' AND ReleasedAt IS NOT NULL")
$attemptsA = [int](Invoke-Sql -Sql "SELECT COUNT(*) FROM BookingAttempts WHERE ReservationId = '$($holdA.id)' AND Reason = 4")

$chargePass = (
    $charge.Status -eq 409 -and
    $charge.Json.error -like '*hold expired*' -and
    $statusAfterCharge -eq 3 -and
    $seatAvailableAfterCharge -and
    $releasedA -ge 1 -and
    $attemptsA -ge 1
)

# ---------- (b) worker expiry without a charge ----------
$holdB = New-Hold -SeatId $available[1].seatId
Set-HoldExpired -ReservationId $holdB.id

$watch = [System.Diagnostics.Stopwatch]::StartNew()
$statusB = -1
$deadline = (Get-Date).AddSeconds(25)
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 500
    $current = Invoke-Api -Method GET -Path "/reservations/$($holdB.id)" -Token $token
    if ($current.Status -eq 200 -and $current.Json) {
        $statusB = [int]$current.Json.status
        if ($statusB -eq 3) { break }
    }
}
$watch.Stop()
$elapsedB = [math]::Round($watch.Elapsed.TotalSeconds, 2)

$seatAvailableAfterWorker = Get-SeatAvailable -SeatId $available[1].seatId
$releasedB = [int](Invoke-Sql -Sql "SELECT COUNT(*) FROM ReservationSeats WHERE ReservationId = '$($holdB.id)' AND ReleasedAt IS NOT NULL")
$attemptsB = [int](Invoke-Sql -Sql "SELECT COUNT(*) FROM BookingAttempts WHERE ReservationId = '$($holdB.id)' AND Reason = 4")

$workerPass = (
    $statusB -eq 3 -and
    $elapsedB -le 25 -and
    $seatAvailableAfterWorker -and
    $releasedB -ge 1 -and
    $attemptsB -ge 1
)

$scenario = [ordered]@{
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    baseUrl        = $BaseUrl
    showtimeId     = $showtimeId
    chargeOnStaleHold = [ordered]@{
        reservationId          = $holdA.id
        httpStatus             = $charge.Status
        error                  = $charge.Json.error
        reservationStatusAfter = $statusAfterCharge
        statusName             = 'Expired'
        seatAvailableAfter    = $seatAvailableAfterCharge
        releasedSeatRows       = $releasedA
        pendingExpiredAttempts = $attemptsA
        pass                   = $chargePass
    }
    workerExpiry = [ordered]@{
        reservationId          = $holdB.id
        expiredAfterSeconds    = $elapsedB
        pollTimeoutSeconds     = 25
        reservationStatusAfter = $statusB
        statusName             = 'Expired'
        seatAvailableAfter     = $seatAvailableAfterWorker
        releasedSeatRows       = $releasedB
        pendingExpiredAttempts = $attemptsB
        pass                   = $workerPass
    }
    pass = ($chargePass -and $workerPass)
}

$json = $scenario | ConvertTo-Json -Depth 10
[System.IO.File]::WriteAllText($OutPath, $json, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "[S3] charge stale hold -> $($charge.Status) ($($charge.Json.error))"
Write-Host "[S3]   reservation=$statusAfterCharge seatAvailable=$seatAvailableAfterCharge released=$releasedA attempts=$attemptsA"
Write-Host "[S3] worker expiry -> status=$statusB after ${elapsedB}s seatAvailable=$seatAvailableAfterWorker released=$releasedB attempts=$attemptsB"
Write-Host "[S3] pass=$($scenario.pass)"

if (-not $scenario.pass) { exit 1 }
