using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

// Sprint 15 concurrency/stress harness. It runs against an isolated API instance
// (see tests/stress/run-stress.ps1) so the developer's LocalDB data is untouched.

var cli = CliOptions.Parse(args);
var jsonOpts = new JsonSerializerOptions(JsonSerializerDefaults.Web);
using var http = new HttpClient
{
    BaseAddress = new Uri(cli.BaseUrl),
    Timeout = TimeSpan.FromSeconds(120)
};

Console.WriteLine($"[stress] base={cli.BaseUrl} users={cli.Users}");
await WaitForHealthAsync(http);

// ---------- setup ----------
var admin = await LoginAsync(http, "admin", "admin");
Console.WriteLine("[setup] admin token acquired");

var runId = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
var cinema = await PostJsonAsync<IdResponse>(http, "/cinemas", admin.Token,
    new { name = $"Stress Cinema {runId}", address = "Stress Lab" });
var hall = await PostJsonAsync<IdResponse>(http, $"/cinemas/{cinema.Id}/halls", admin.Token,
    new { name = $"Stress Hall {runId}", rowSizes = new[] { 60 } });
var movie = await PostJsonAsync<IdResponse>(http, "/movies", admin.Token, new
{
    title = $"Stress Movie {runId}",
    description = "Synthetic movie for stress testing",
    posterUrl = "",
    durationMinutes = 120,
    availability = new[]
    {
        new
        {
            cinemaId = cinema.Id,
            availableFrom = "2026-11-01T00:00:00Z",
            availableUntil = "2026-12-31T23:59:59Z"
        }
    }
});

async Task<IdResponse> CreateShowtimeAsync(string iso) =>
    await PostJsonAsync<IdResponse>(http, "/showtimes", admin.Token, new
    {
        movieId = movie.Id,
        hallId = hall.Id,
        startTime = iso,
        price = 100m,
        currency = "EGP"
    });

var st1 = await CreateShowtimeAsync("2026-12-02T18:00:00Z");
var st2 = await CreateShowtimeAsync("2026-12-03T18:00:00Z");
var st3 = await CreateShowtimeAsync("2026-12-04T18:00:00Z");
var st4 = await CreateShowtimeAsync("2026-12-05T18:00:00Z");
Console.WriteLine($"[setup] cinema={cinema.Id} hall={hall.Id} movie={movie.Id}");

// ---------- users ----------
var users = new List<UserSession>();
for (var i = 1; i <= cli.Users; i++)
{
    var username = $"stress{i}";
    var signup = await SendAsync(http, HttpMethod.Post, "/account/signup", null,
        new { username, email = $"{username}@example.com", password = "secret123" });
    if (!signup.IsSuccessStatusCode && signup.StatusCode != HttpStatusCode.Conflict)
        throw new InvalidOperationException(
            $"Signup {username} -> {(int)signup.StatusCode}: {await signup.Content.ReadAsStringAsync()}");

    var login = await LoginAsync(http, username, "secret123");
    users.Add(new UserSession(username, login.Token));
}
Console.WriteLine($"[setup] users ready: {users.Count}");

// ---------- scenario 1: N users race for the same seat ----------
var seats1 = await GetJsonAsync<SeatsResponse>(http, $"/showtimes/{st1.Id}/seats", users[0].Token);
var target1 = seats1.Seats.First(s => s.IsAvailable);
var barrier1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var tasks1 = users.Select(u => Task.Run(async () =>
{
    await barrier1.Task;
    var sw = Stopwatch.StartNew();
    var res = await SendAsync(http, HttpMethod.Post, "/reservations", u.Token,
        new { showtimeId = st1.Id, seatIds = new[] { target1.SeatId } });
    sw.Stop();
    return new Attempt((int)res.StatusCode, sw.Elapsed.TotalMilliseconds);
})).ToArray();
barrier1.SetResult();
var attempts1 = await Task.WhenAll(tasks1);

var s1Success = attempts1.Count(a => a.Status is >= 200 and < 300);
var s1Conflict = attempts1.Count(a => a.Status == 409);
var s1Other = attempts1.Length - s1Success - s1Conflict;
var s1Active = (await GetJsonAsync<List<AdminReservation>>(
        http, $"/admin/reservations?showtimeId={st1.Id}", admin.Token))
    .Where(r => r.Status is 0 or 1).ToList();
var s1WinnerSeats = s1Active.FirstOrDefault()?.Seats.Count(s => !s.Released) ?? 0;
Console.WriteLine($"[S1] success={s1Success} conflict={s1Conflict} other={s1Other} " +
                  $"active={s1Active.Count} winnerSeats={s1WinnerSeats}");

// ---------- scenario 2: overlapping multi-seat bookings (A1/A4) ----------
var seats2 = await GetJsonAsync<SeatsResponse>(http, $"/showtimes/{st2.Id}/seats", users[0].Token);
var available2 = seats2.Seats.Where(s => s.IsAvailable).ToList();
var anchor = available2[0];
var companions = available2.Skip(1).Take(users.Count).ToList();
var n2 = Math.Min(users.Count, companions.Count);
var barrier2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var tasks2 = Enumerable.Range(0, n2).Select(i => Task.Run(async () =>
{
    await barrier2.Task;
    var res = await SendAsync(http, HttpMethod.Post, "/reservations", users[i].Token,
        new { showtimeId = st2.Id, seatIds = new[] { anchor.SeatId, companions[i].SeatId } });
    return new Attempt((int)res.StatusCode, 0);
})).ToArray();
barrier2.SetResult();
var attempts2 = await Task.WhenAll(tasks2);

var s2Success = attempts2.Count(a => a.Status is >= 200 and < 300);
var s2Conflict = attempts2.Count(a => a.Status == 409);
var s2Other = attempts2.Length - s2Success - s2Conflict;
var s2Active = (await GetJsonAsync<List<AdminReservation>>(
        http, $"/admin/reservations?showtimeId={st2.Id}", admin.Token))
    .Where(r => r.Status is 0 or 1).ToList();
var s2WinnerSeats = s2Active.FirstOrDefault()?.Seats.Count(s => !s.Released) ?? 0;
Console.WriteLine($"[S2] success={s2Success} conflict={s2Conflict} other={s2Other} " +
                  $"active={s2Active.Count} winnerSeats={s2WinnerSeats}");

// ---------- scenario 4: webhook replay storm ----------
var seats4 = await GetJsonAsync<SeatsResponse>(http, $"/showtimes/{st4.Id}/seats", users[0].Token);
var seat4 = seats4.Seats.First(s => s.IsAvailable);
var res4 = await PostJsonAsync<ReservationResponse>(http, "/reservations", users[0].Token,
    new { showtimeId = st4.Id, seatIds = new[] { seat4.SeatId } });
var charge4 = await PostJsonAsync<ChargeResponse>(http, $"/payments/{res4.Id}/charge", users[0].Token,
    new { idempotencyKey = "stress-webhook", currency = "EGP" });
if (!charge4.IsConfirmed || charge4.Payment?.GatewayPaymentId is null)
    throw new InvalidOperationException($"Charge did not confirm: {charge4.Status}");
var gatewayId = charge4.Payment.GatewayPaymentId;

var barrier4 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var webhookTasks = Enumerable.Range(0, 100).Select(_ => Task.Run(async () =>
{
    await barrier4.Task;
    var r = await SendAsync(http, HttpMethod.Post, "/payments/gateway/webhook", null,
        new { eventType = "succeeded", gatewayPaymentId = gatewayId, failureReason = (string?)null },
        cli.WebhookSecret);
    return (int)r.StatusCode;
})).ToArray();
barrier4.SetResult();
var webhookStatuses = await Task.WhenAll(webhookTasks);
var payments4 = await GetJsonAsync<List<PaymentResponse>>(http, $"/payments/{res4.Id}", users[0].Token);
Console.WriteLine($"[S4] webhook200={webhookStatuses.Count(s => s == 200)}/{webhookStatuses.Length} " +
                  $"payments={payments4.Count} status={payments4.FirstOrDefault()?.Status}");

// ---------- scenario 5: browse/seat load ----------
var loadWorkers = users.Take(Math.Min(20, users.Count)).ToList();
var wall = Stopwatch.StartNew();
var loadTasks = loadWorkers.Select(u => Task.Run(async () =>
{
    var lat = new List<double>(30);
    var errs = 0;
    for (var it = 0; it < 15; it++)
    {
        var sw = Stopwatch.StartNew();
        var m = await SendAsync(http, HttpMethod.Get, "/movies?date=2026-12-02", admin.Token, null);
        sw.Stop();
        lat.Add(sw.Elapsed.TotalMilliseconds);
        if (!m.IsSuccessStatusCode) errs++;

        sw.Restart();
        var s = await SendAsync(http, HttpMethod.Get, $"/showtimes/{st1.Id}/seats", u.Token, null);
        sw.Stop();
        lat.Add(sw.Elapsed.TotalMilliseconds);
        if (!s.IsSuccessStatusCode) errs++;
    }
    return (Latencies: lat, Errors: errs);
})).ToArray();
var loadResults = await Task.WhenAll(loadTasks);
wall.Stop();

var latencies = loadResults.SelectMany(r => r.Latencies).OrderBy(x => x).ToList();
var loadErrors = loadResults.Sum(r => r.Errors);
double Pct(double p)
{
    if (latencies.Count == 0) return 0;
    var idx = (int)Math.Ceiling(p / 100.0 * latencies.Count) - 1;
    return latencies[Math.Clamp(idx, 0, latencies.Count - 1)];
}
var throughput = latencies.Count / wall.Elapsed.TotalSeconds;
Console.WriteLine($"[S5] requests={latencies.Count} errors={loadErrors} " +
                  $"p95={Pct(95):F1}ms throughput={throughput:F1}/s");

// ---------- results ----------
var results = new
{
    runId,
    baseUrl = cli.BaseUrl,
    generatedAtUtc = DateTime.UtcNow,
    users = users.Count,
    setup = new
    {
        cinemaId = cinema.Id,
        hallId = hall.Id,
        movieId = movie.Id,
        showtime1 = st1.Id,
        showtime2 = st2.Id,
        showtime3 = st3.Id,
        showtime4 = st4.Id
    },
    scenario1_sameSeatRace = new
    {
        concurrency = attempts1.Length,
        success = s1Success,
        conflict409 = s1Conflict,
        other = s1Other,
        activeReservations = s1Active.Count,
        winnerActiveSeats = s1WinnerSeats
    },
    scenario2_multiSeatAtomicity = new
    {
        concurrency = attempts2.Length,
        success = s2Success,
        conflict409 = s2Conflict,
        other = s2Other,
        activeReservations = s2Active.Count,
        winnerActiveSeats = s2WinnerSeats
    },
    scenario4_webhookReplay = new
    {
        replays = webhookStatuses.Length,
        ok200 = webhookStatuses.Count(s => s == 200),
        non200 = webhookStatuses.Count(s => s != 200),
        paymentCount = payments4.Count,
        paymentStatus = payments4.FirstOrDefault()?.Status,
        refunded = payments4.FirstOrDefault()?.IsRefunded
    },
    scenario5_load = new
    {
        workers = loadWorkers.Count,
        iterationsPerWorker = 15,
        requests = latencies.Count,
        errors = loadErrors,
        errorRatePct = latencies.Count == 0 ? 0 : Math.Round(loadErrors * 100.0 / latencies.Count, 2),
        p50Ms = Math.Round(Pct(50), 1),
        p95Ms = Math.Round(Pct(95), 1),
        p99Ms = Math.Round(Pct(99), 1),
        maxMs = Math.Round(latencies.Count == 0 ? 0 : latencies[^1], 1),
        throughputRps = Math.Round(throughput, 1),
        wallSeconds = Math.Round(wall.Elapsed.TotalSeconds, 2)
    }
};

var outPath = Path.GetFullPath(cli.OutPath);
Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
File.WriteAllText(outPath, JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"[done] wrote {outPath}");

// ---------- helpers ----------
async Task WaitForHealthAsync(HttpClient client)
{
    for (var i = 0; i < 120; i++)
    {
        try
        {
            var res = await client.GetAsync("/health");
            if (res.IsSuccessStatusCode) return;
        }
        catch
        {
            // not ready yet
        }
        await Task.Delay(500);
    }
    throw new InvalidOperationException("API did not become healthy.");
}

async Task<LoginResponse> LoginAsync(HttpClient client, string user, string pass)
{
    var res = await SendAsync(client, HttpMethod.Post, "/account/login", null,
        new { usernameOrEmail = user, password = pass });
    if (!res.IsSuccessStatusCode)
        throw new InvalidOperationException(
            $"Login {user} -> {(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
    return (await res.Content.ReadFromJsonAsync<LoginResponse>(jsonOpts))!;
}

async Task<HttpResponseMessage> SendAsync(
    HttpClient client, HttpMethod method, string path, string? token, object? body,
    string? gatewaySecret = null)
{
    using var req = new HttpRequestMessage(method, path);
    if (!string.IsNullOrEmpty(token))
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    if (!string.IsNullOrEmpty(gatewaySecret))
        req.Headers.TryAddWithoutValidation("X-Gateway-Secret", gatewaySecret);
    if (body is not null)
        req.Content = JsonContent.Create(body, options: jsonOpts);
    return await client.SendAsync(req);
}

async Task<T> PostJsonAsync<T>(HttpClient client, string path, string token, object body)
{
    var res = await SendAsync(client, HttpMethod.Post, path, token, body);
    if (!res.IsSuccessStatusCode)
        throw new InvalidOperationException(
            $"POST {path} -> {(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
    return (await res.Content.ReadFromJsonAsync<T>(jsonOpts))!;
}

async Task<T> GetJsonAsync<T>(HttpClient client, string path, string token)
{
    var res = await SendAsync(client, HttpMethod.Get, path, token, null);
    if (!res.IsSuccessStatusCode)
        throw new InvalidOperationException(
            $"GET {path} -> {(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
    return (await res.Content.ReadFromJsonAsync<T>(jsonOpts))!;
}

// ---------- types ----------
sealed record IdResponse(Guid Id);
sealed record LoginResponse(string Token, AuthUser User);
sealed record AuthUser(string Id, string Username, string Email, string Role);
sealed record SeatsResponse(List<SeatInfo> Seats);
sealed record SeatInfo(Guid SeatId, string Label, bool IsAvailable);
sealed record ReservationResponse(Guid Id, int Status, List<ReservationSeat> Seats);
sealed record ReservationSeat(Guid SeatId, string SeatLabel, bool Released);
sealed record AdminReservation(Guid Id, int Status, List<AdminSeat> Seats);
sealed record AdminSeat(Guid SeatId, string SeatLabel, bool Released);
sealed record ChargeResponse(Guid ReservationId, string Status, bool IsConfirmed, PaymentResponse? Payment);
sealed record PaymentResponse(Guid Id, string Status, bool IsRefunded, string? GatewayPaymentId);
sealed record Attempt(int Status, double ElapsedMs);
sealed record UserSession(string Username, string Token);

sealed class CliOptions
{
    public string BaseUrl { get; set; } = "http://localhost:5055";
    public int Users { get; set; } = 50;
    public string WebhookSecret { get; set; } = "DEV_ONLY_CHANGE_ME_gateway_webhook_secret";
    public string OutPath { get; set; } = "tests/stress/results.json";

    public static CliOptions Parse(string[] args)
    {
        var o = new CliOptions();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--base": o.BaseUrl = args[++i]; break;
                case "--users": o.Users = int.Parse(args[++i]); break;
                case "--secret": o.WebhookSecret = args[++i]; break;
                case "--out": o.OutPath = args[++i]; break;
                default: throw new ArgumentException($"Unknown argument: {args[i]}");
            }
        }
        return o;
    }
}
