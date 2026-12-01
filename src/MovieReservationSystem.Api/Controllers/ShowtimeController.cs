using MovieReservationSystem.Infrastructure.Concurrency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure.Notifications;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[Route("showtimes")]
public class ShowtimeController : ControllerBase
{
    private readonly MovieReservationDbContext _db;
    private readonly NotificationOutboxService _notifications;

    public ShowtimeController(MovieReservationDbContext db, NotificationOutboxService notifications)
    {
        _db = db;
        _notifications = notifications;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? movieId,
        [FromQuery] Guid? hallId,
        [FromQuery] DateTime? date,
        CancellationToken ct)
    {
        var query = _db.Showtimes
            .Include(s => s.Movie)
            .Include(s => s.Hall).ThenInclude(h => h.Cinema)
            .AsQueryable();

        if (movieId is not null) query = query.Where(s => s.MovieId == movieId);
        if (hallId is not null) query = query.Where(s => s.HallId == hallId);
        if (date is not null)
        {
            var (from, to) = CinemaClock.UtcDay(date.Value);
            query = query.Where(s => s.StartTime >= from && s.StartTime < to);
        }

        var showtimes = await query
            .OrderBy(s => s.StartTime)
            .Select(s => new ShowtimeResponse(
                s.Id, s.MovieId, s.Movie.Title, s.HallId, s.Hall.Name,
                s.Hall.CinemaId, s.Hall.Cinema.Name, s.StartTime, s.Price, s.Currency, s.CreatedAt,
                s.IsCancelled, s.CancelledAt))
            .ToListAsync(ct);

        return Ok(showtimes);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var showtime = await _db.Showtimes
            .Where(s => s.Id == id)
            .Include(s => s.Movie)
            .Include(s => s.Hall).ThenInclude(h => h.Cinema)
            .Select(s => new ShowtimeResponse(
                s.Id, s.MovieId, s.Movie.Title, s.HallId, s.Hall.Name,
                s.Hall.CinemaId, s.Hall.Cinema.Name, s.StartTime, s.Price, s.Currency, s.CreatedAt,
                s.IsCancelled, s.CancelledAt))
            .FirstOrDefaultAsync(ct);

        return showtime is null
            ? NotFound(new { error = "Showtime not found." })
            : Ok(showtime);
    }

    /// <summary>C9/C12/D9: every hall seat with its availability for this showtime.</summary>
    [HttpGet("{id:guid}/seats")]
    public async Task<IActionResult> Seats(Guid id, CancellationToken ct)
    {
        var showtime = await _db.Showtimes.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        if (showtime is null) return NotFound(new { error = "Showtime not found." });

        var seats = await _db.Seats
            .Where(s => s.HallId == showtime.HallId)
            .ToListAsync(ct);
        var taken = (await _db.ReservationSeats
                .Where(rs => rs.ShowtimeId == id && rs.ReleasedAt == null)
                .Select(rs => rs.SeatId)
                .ToListAsync(ct))
            .ToHashSet();

        return Ok(new
        {
            showtimeId = id,
            hallId = showtime.HallId,
            capacity = seats.Count,
            available = seats.Count - taken.Count,
            seats = SeatAvailabilityService.Build(seats, taken)
        });
    }

    /// <summary>U6/D24: admin seat grid derived from seats + active ReservationSeats; no schema change.</summary>
    [HttpGet("{id:guid}/seat-map")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SeatMap(Guid id, CancellationToken ct)
    {
        var showtime = await _db.Showtimes.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        if (showtime is null) return NotFound(new { error = "Showtime not found." });

        var seats = await _db.Seats
            .Where(s => s.HallId == showtime.HallId)
            .OrderBy(s => s.Row).ThenBy(s => s.Number)
            .Select(s => new { s.Id, s.Row, s.Number, s.Label })
            .ToListAsync(ct);

        var active = await _db.ReservationSeats
            .Where(rs => rs.ShowtimeId == id && rs.ReleasedAt == null)
            .Select(rs => new
            {
                rs.SeatId,
                rs.ReservationId,
                Status = rs.Reservation.Status,
                Username = rs.Reservation.User.Username,
                rs.Reservation.ExpiresAt
            })
            .ToListAsync(ct);
        var bySeat = new Dictionary<Guid, (Guid ReservationId, string Username, ReservationStatus Status, DateTime? ExpiresAt)>();
        foreach (var hold in active)
            bySeat.TryAdd(hold.SeatId, (hold.ReservationId, hold.Username, hold.Status, hold.ExpiresAt));

        var now = DateTime.UtcNow;
        var rows = seats
            .GroupBy(s => s.Row)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new SeatMapRow(g.Key, g.Select(s =>
            {
                if (!bySeat.TryGetValue(s.Id, out var hold))
                    return new SeatMapSeat(s.Id, s.Label, s.Number, "Available", null, null);

                var status = hold.Status switch
                {
                    ReservationStatus.Confirmed => "Booked",
                    ReservationStatus.Pending when hold.ExpiresAt > now => "Held",
                    _ => "Available"
                };
                var occupied = status is "Booked" or "Held";
                return new SeatMapSeat(s.Id, s.Label, s.Number, status,
                    occupied ? hold.ReservationId : null,
                    occupied ? hold.Username : null);
            }).ToList()))
            .ToList();

        return Ok(new SeatMapResponse(id, showtime.HallId, seats.Count, rows));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] ShowtimeCreateRequest request, CancellationToken ct)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await BookingLock.AcquireAsync(_db, ct);
        var movie = await _db.Movies.FirstOrDefaultAsync(m => m.Id == request.MovieId, ct);
        if (movie is null) return NotFound(new { error = "Movie not found." });

        var hall = await _db.Halls
            .Include(h => h.Cinema)
            .FirstOrDefaultAsync(h => h.Id == request.HallId, ct);
        if (hall is null) return NotFound(new { error = "Hall not found." });

        var availability = await _db.MovieAvailabilities
            .FirstOrDefaultAsync(a => a.MovieId == movie.Id && a.CinemaId == hall.CinemaId, ct);

        var existing = await _db.Showtimes
            .Where(s => s.HallId == hall.Id)
            .Include(s => s.Movie)
            .ToListAsync(ct);

        var currency = string.IsNullOrWhiteSpace(request.Currency) ? "EGP" : request.Currency.Trim().ToUpperInvariant();

        var (ok, error) = ShowtimeService.ValidateNewShowtime(
            movie, hall, availability, request.StartTime, request.Price, currency, existing);

        if (!ok) return BadRequest(new { error });

        var showtime = new Showtime
        {
            MovieId = movie.Id,
            HallId = hall.Id,
            StartTime = request.StartTime,
            Price = request.Price,
            Currency = currency
        };

        _db.Showtimes.Add(showtime);
        await _db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
        var created = await _db.Showtimes
            .Where(s => s.Id == showtime.Id)
            .Include(s => s.Movie)
            .Include(s => s.Hall).ThenInclude(h => h.Cinema)
            .Select(s => new ShowtimeResponse(
                s.Id, s.MovieId, s.Movie.Title, s.HallId, s.Hall.Name,
                s.Hall.CinemaId, s.Hall.Cinema.Name, s.StartTime, s.Price, s.Currency, s.CreatedAt,
                s.IsCancelled, s.CancelledAt))
            .FirstAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = showtime.Id }, created);
    }

    /// <summary>
    /// C32: admin cancels a showtime. Affected reservations become ShowtimeCancelled,
    /// seats are released (D6), confirmed payments queue a full provider refund (U8), and
    /// affected users are queued for notification (C36). The showtime stays for history.
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await BookingLock.AcquireAsync(_db, ct);
        var showtime = await _db.Showtimes
            .Include(s => s.Movie)
            .Include(s => s.Hall).ThenInclude(h => h.Cinema)
            .FirstOrDefaultAsync(s => s.Id == id, ct);
        if (showtime is null) return NotFound(new { error = "Showtime not found." });
        if (showtime.IsCancelled) return Conflict(new { error = "Showtime is already cancelled." });

        var now = DateTime.UtcNow;
        showtime.IsCancelled = true;
        showtime.CancelledAt = now;

        var reservations = await _db.Reservations
            .Include(r => r.Seats)
            .Where(r => r.ShowtimeId == id
                        && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed))
            .ToListAsync(ct);
        foreach (var reservation in reservations)
        {
            reservation.Status = ReservationStatus.ShowtimeCancelled;
            foreach (var seat in reservation.Seats.Where(s => s.ReleasedAt is null))
                seat.ReleasedAt = now;
        }

        var reservationIds = reservations.Select(r => r.Id).ToList();
        var payments = reservationIds.Count == 0
            ? new List<Payment>()
            : await _db.Payments
                .Where(p => reservationIds.Contains(p.ReservationId)
                            && p.Status == PaymentService.Received && !p.IsRefunded)
                .ToListAsync(ct);
        foreach (var payment in payments)
        {
            RefundIntent.Queue(payment, "Showtime cancelled by admin.");
        }

        var userIds = reservations.Select(r => r.UserId).Distinct().ToList();
        var users = userIds.Count == 0
            ? new List<User>()
            : await _db.Users.Where(u => userIds.Contains(u.Id)).ToListAsync(ct);
        foreach (var user in users)
            _notifications.EnqueueUserShowtimeCancelled(
                user.Email, id, showtime.Movie.Title, showtime.Hall.Cinema.Name, showtime.Hall.Name,
                showtime.StartTime, reservations.Count(r => r.UserId == user.Id));

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Ok(new ShowtimeCancelResponse(id, reservations.Count, payments.Count, users.Count));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var showtime = await _db.Showtimes.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (showtime is null) return NotFound(new { error = "Showtime not found." });

        if (await _db.Reservations.AnyAsync(r => r.ShowtimeId == id, ct))
            return BadRequest(new { error = "Cannot delete a showtime that has reservations. Cancel it via the admin flow instead." });

        _db.Showtimes.Remove(showtime);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
