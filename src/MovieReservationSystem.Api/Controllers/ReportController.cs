using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[Route("reports")]
[Authorize(Roles = "Admin")]
public class ReportController : ControllerBase
{
    private readonly MovieReservationDbContext _db;
    public ReportController(MovieReservationDbContext db) => _db = db;

    /// <summary>C35/D2: per-showtime reserved vs available seats.</summary>
    [HttpGet("capacity")]
    public async Task<IActionResult> Capacity(
        [FromQuery] Guid? movieId,
        [FromQuery] Guid? hallId,
        [FromQuery] DateTime? date,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? format,
        CancellationToken ct)
    {
        var showtimesQuery = _db.Showtimes
            .Include(s => s.Movie)
            .Include(s => s.Hall).ThenInclude(h => h.Cinema)
            .AsQueryable();

        if (movieId.HasValue) showtimesQuery = showtimesQuery.Where(s => s.MovieId == movieId.Value);
        if (hallId.HasValue) showtimesQuery = showtimesQuery.Where(s => s.HallId == hallId.Value);
        if (date.HasValue)
        {
            var (dayFrom, dayTo) = MovieReservationSystem.Core.Services.CinemaClock.UtcDay(date.Value);
            showtimesQuery = showtimesQuery.Where(s => s.StartTime >= dayFrom && s.StartTime < dayTo);
        }
        if (from.HasValue) showtimesQuery = showtimesQuery.Where(s => s.StartTime >= from.Value);
        if (to.HasValue) showtimesQuery = showtimesQuery.Where(s => s.StartTime <= to.Value);

        var showtimes = await showtimesQuery.OrderBy(s => s.StartTime).ToListAsync(ct);

        var showtimeIds = showtimes.Select(s => s.Id).ToList();
        var reservedCounts = showtimeIds.Count == 0
            ? new List<(Guid ShowtimeId, int Count)>()
            : (await _db.ReservationSeats
                .Where(rs => showtimeIds.Contains(rs.ShowtimeId) && rs.ReleasedAt == null)
                .GroupBy(rs => rs.ShowtimeId)
                .Select(g => new { ShowtimeId = g.Key, Count = g.Count() })
                .ToListAsync(ct))
                .Select(x => (x.ShowtimeId, x.Count)).ToList();
        var reservedMap = reservedCounts.ToDictionary(x => x.ShowtimeId, x => x.Count);

        var hallIds = showtimes.Select(s => s.HallId).Distinct().ToList();
        var hallCaps = hallIds.Count == 0
            ? new List<(Guid HallId, int Count)>()
            : (await _db.Seats
                .Where(s => hallIds.Contains(s.HallId))
                .GroupBy(s => s.HallId)
                .Select(g => new { HallId = g.Key, Count = g.Count() })
                .ToListAsync(ct))
                .Select(x => (x.HallId, x.Count)).ToList();
        var capMap = hallCaps.ToDictionary(x => x.HallId, x => x.Count);

        var items = showtimes.Select(s =>
        {
            var cap = capMap.GetValueOrDefault(s.HallId, 0);
            var res = reservedMap.GetValueOrDefault(s.Id, 0);
            return new CapacityReportItem(
                s.Id, s.MovieId, s.Movie.Title, s.Hall.CinemaId, s.Hall.Cinema.Name,
                s.HallId, s.Hall.Name, s.StartTime, s.Price, s.Currency, s.IsCancelled,
                cap, res, cap - res);
        }).ToList();

        if (IsCsv(format))
        {
            var csv = ToCsv(
                new[] { "ShowtimeId", "Movie", "Cinema", "Hall", "Start", "Price", "Currency", "Cancelled", "Capacity", "Reserved", "Available" },
                items.Select(i => new[]
                {
                    i.ShowtimeId.ToString(), i.MovieTitle, i.CinemaName, i.HallName,
                    i.StartTime.ToString("u"), i.Price.ToString("0.00"), i.Currency,
                    i.IsCancelled.ToString(), i.Capacity.ToString(), i.Reserved.ToString(), i.Available.ToString()
                }));
            return Content(csv, "text/csv; charset=utf-8", System.Text.Encoding.UTF8);
        }

        return Ok(items);
    }

    /// <summary>D11: revenue = sum of locked prices of Confirmed reservations.</summary>
    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] Guid? movieId,
        [FromQuery] string? format,
        CancellationToken ct)
    {
        var query = _db.Reservations
            .Include(r => r.Seats)
            .Include(r => r.Showtime).ThenInclude(s => s.Movie)
            .Include(r => r.Showtime).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
            .Where(r => r.Status == ReservationStatus.Confirmed)
            .AsQueryable();

        if (from.HasValue) query = query.Where(r => r.Showtime.StartTime >= from.Value);
        if (to.HasValue) query = query.Where(r => r.Showtime.StartTime <= to.Value);
        if (movieId.HasValue) query = query.Where(r => r.Showtime.MovieId == movieId.Value);

        var reservations = await query.ToListAsync(ct);

        var items = reservations
            .GroupBy(r => r.ShowtimeId)
            .Select(g =>
            {
                var st = g.First().Showtime;
                var confirmedSeats = g.Sum(r => r.Seats.Count);
                var revenue = g.Sum(r => r.Seats.Sum(s => s.PriceLocked));
                return new RevenueShowtimeItem(
                    st.Id, st.Movie.Title, st.Hall.Cinema.Name, st.Hall.Name,
                    st.StartTime, st.Currency, confirmedSeats, revenue);
            })
            .OrderBy(x => x.StartTime)
            .ToList();

        var totals = items
            .GroupBy(i => i.Currency)
            .Select(g => new RevenueByCurrency(g.Sum(i => i.Revenue), g.Key))
            .OrderBy(t => t.Currency)
            .ToList();

        var report = new RevenueReport(totals, items);

        if (IsCsv(format))
        {
            var csv = ToCsv(
                new[] { "ShowtimeId", "Movie", "Cinema", "Hall", "Start", "Currency", "ConfirmedSeats", "Revenue" },
                items.Select(i => new[]
                {
                    i.ShowtimeId.ToString(), i.MovieTitle, i.CinemaName, i.HallName,
                    i.StartTime.ToString("u"), i.Currency, i.ConfirmedSeats.ToString(),
                    i.Revenue.ToString("0.00")
                }));
            return Content(csv, "text/csv; charset=utf-8", System.Text.Encoding.UTF8);
        }

        return Ok(report);
    }

    /// <summary>C35/U13: failed booking attempts, including 'already_taken'.</summary>
    [HttpGet("failed-booking-attempts")]
    public async Task<IActionResult> FailedBookingAttempts(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int? reason,
        [FromQuery] Guid? showtimeId,
        [FromQuery] Guid? userId,
        [FromQuery] Guid? movieId,
        [FromQuery] string? format,
        CancellationToken ct)
    {
        var query = _db.BookingAttempts
            .Include(ba => ba.User)
            .Include(ba => ba.Showtime).ThenInclude(s => s.Movie)
            .Include(ba => ba.Showtime).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
            .AsQueryable();

        if (from.HasValue) query = query.Where(ba => ba.AttemptedAt >= from.Value);
        if (to.HasValue) query = query.Where(ba => ba.AttemptedAt <= to.Value);
        if (reason.HasValue) query = query.Where(ba => (int)ba.Reason == reason.Value);
        if (showtimeId.HasValue) query = query.Where(ba => ba.ShowtimeId == showtimeId.Value);
        if (userId.HasValue) query = query.Where(ba => ba.UserId == userId.Value);
        if (movieId.HasValue) query = query.Where(ba => ba.Showtime.MovieId == movieId.Value);

        var items = await query
            .OrderByDescending(ba => ba.AttemptedAt)
            .Select(ba => new FailedBookingAttemptItem(
                ba.Id, ba.UserId, ba.User.Username, ba.ShowtimeId,
                ba.Showtime.Movie.Title, ba.Showtime.Hall.Cinema.Name, ba.Showtime.Hall.Name,
                ba.Showtime.StartTime, ba.Reason.ToString(), ba.SeatLabels, ba.AttemptedAt, ba.ReservationId))
            .ToListAsync(ct);

        if (IsCsv(format))
        {
            var csv = ToCsv(
                new[] { "Id", "User", "ShowtimeId", "Movie", "Cinema", "Hall", "Start", "Reason", "Seats", "AttemptedAt", "ReservationId" },
                items.Select(i => new[]
                {
                    i.Id.ToString(), i.Username, i.ShowtimeId.ToString(), i.MovieTitle, i.CinemaName, i.HallName,
                    i.StartTime.ToString("u"), i.Reason, i.SeatLabels, i.AttemptedAt.ToString("u"),
                    i.ReservationId?.ToString() ?? string.Empty
                }));
            return Content(csv, "text/csv; charset=utf-8", System.Text.Encoding.UTF8);
        }

        return Ok(items);
    }

    private static bool IsCsv(string? format) =>
        string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase);

    private static string ToCsv(IEnumerable<string> header, IEnumerable<IEnumerable<string>> rows)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(string.Join(",", header.Select(EscapeCsv)));
        foreach (var row in rows)
            sb.AppendLine(string.Join(",", row.Select(EscapeCsv)));
        return sb.ToString();
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }
}