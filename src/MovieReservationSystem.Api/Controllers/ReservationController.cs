using Microsoft.AspNetCore.RateLimiting;
using MovieReservationSystem.Infrastructure.Concurrency;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[EnableRateLimiting("booking")]
[Route("reservations")]
[Authorize]
public class ReservationController : ControllerBase
{
    private readonly MovieReservationDbContext _db;

    public ReservationController(MovieReservationDbContext db) => _db = db;

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("Admin");

    /// <summary>C34: the current user's reservations, optionally filtered by status.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] ReservationStatus? status, CancellationToken ct)
    {
        var userId = CurrentUserId;
        var query = _db.Reservations.Where(r => r.UserId == userId);
        if (status.HasValue) query = query.Where(r => r.Status == status.Value);

        var items = await Project(query.OrderByDescending(r => r.CreatedAt)).ToListAsync(ct);
        return Ok(items);
    }

    /// <summary>C28/C34: full ticket details. Owners and admins only.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var userId = CurrentUserId;
        var query = _db.Reservations.Where(r => r.Id == id);
        if (!IsAdmin) query = query.Where(r => r.UserId == userId);

        var item = await Project(query).FirstOrDefaultAsync(ct);
        return item is null
            ? NotFound(new { error = "Reservation not found." })
            : Ok(item);
    }

    /// <summary>
    /// C9/A1/A4: claim every selected seat in one transaction. A2/A3 are enforced by a
    /// filtered unique index; a race is translated to 409 with the taken seats (U2).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ReservationCreateRequest request, CancellationToken ct)
    {
        // U12: users book; admins view/manage reservations.
        if (IsAdmin) return Forbid();

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await BookingLock.AcquireAsync(_db, ct);
        if (await _db.Reservations.CountAsync(r => r.UserId == CurrentUserId
                && r.Status == ReservationStatus.Pending && r.ExpiresAt > DateTime.UtcNow, ct) >= 3)
            return StatusCode(429, new { error = "At most three active holds per account. Pay or cancel a hold first." });

        var seatIds = request.SeatIds ?? new List<Guid>();
        var (valid, error) = ReservationService.ValidateSeatSelection(seatIds);
        if (!valid) return BadRequest(new { error });

        var showtime = await _db.Showtimes
            .AsNoTracking()
            .Include(s => s.Movie)
            .Include(s => s.Hall).ThenInclude(h => h.Cinema)
            .FirstOrDefaultAsync(s => s.Id == request.ShowtimeId, ct);
        if (showtime is null) return NotFound(new { error = "Showtime not found." });

        var now = DateTime.UtcNow;
        if (showtime.IsCancelled)
            return BadRequest(new { error = "Showtime is cancelled." });
        if (!ReservationService.IsBookable(showtime.StartTime, now))
            return BadRequest(new { error = "Showtime is no longer bookable." });

        var requestedIds = seatIds.Distinct().ToList();
        var seats = await _db.Seats.Where(s => requestedIds.Contains(s.Id)).ToListAsync(ct);
        if (seats.Count != requestedIds.Count || seats.Any(s => s.HallId != showtime.HallId))
            return BadRequest(new { error = "One or more seats do not belong to this showtime's hall." });

        var taken = await TakenSeatsAsync(showtime.Id, requestedIds, ct);
        if (taken.Count > 0)
            return await TakenConflictAsync(taken, requestedIds, showtime.Id, now, ct);

        var reservation = new Reservation
        {
            UserId = CurrentUserId,
            ShowtimeId = showtime.Id,
            Status = ReservationStatus.Pending,
            CreatedAt = now,
            ExpiresAt = ReservationService.HoldExpiresAt(now)
        };
        foreach (var seat in seats)
        {
            reservation.Seats.Add(new ReservationSeat
            {
                SeatId = seat.Id,
                ShowtimeId = showtime.Id,  // denormalised for the DB-level unique index
                PriceLocked = showtime.Price
            });
        }

        _db.Reservations.Add(reservation);
        try
        {
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync(ct);
            _db.ChangeTracker.Clear(); // discard the failed inserts before logging the attempt

            var raced = await TakenSeatsAsync(showtime.Id, requestedIds, ct);
            await RecordFailureAsync(BookingFailureReason.AlreadyTaken, showtime.Id, requestedIds, now, ct);
            return Conflict(new
            {
                error = "One or more seats were taken while you were booking.",
                takenSeatIds = raced.Select(t => t.SeatId).ToList(),
                takenSeats = raced.Select(t => t.SeatLabel).ToList()
            });
        }

        var created = await Project(_db.Reservations.Where(r => r.Id == reservation.Id)).FirstAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = reservation.Id }, created);
    }

    /// <summary>C31/D7: cancel until 30 minutes before the showtime; releases seats (D6).</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await BookingLock.AcquireAsync(_db, ct);
        var userId = CurrentUserId;
        var reservation = await _db.Reservations
            .Include(r => r.Showtime)
            .Include(r => r.Seats)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (reservation is null || (!IsAdmin && reservation.UserId != userId))
            return NotFound(new { error = "Reservation not found." });

        if (reservation.Status is not (ReservationStatus.Pending or ReservationStatus.Confirmed))
            return BadRequest(new { error = $"Reservation is already {reservation.Status}." });

        var now = DateTime.UtcNow;
        if (!ReservationService.CanCancel(reservation.Showtime.StartTime, now))
            return BadRequest(new { error = "Cancellation is only allowed until 30 minutes before showtime." });

        var wasConfirmed = reservation.Status == ReservationStatus.Confirmed;
        reservation.Status = ReservationStatus.Cancelled;
        foreach (var seat in reservation.Seats.Where(s => s.ReleasedAt is null))
            seat.ReleasedAt = now;

        // U8 phase 1: a confirmed ticket's full price is refunded on the original
        // offline receipt. A Pending hold has no payment, so nothing to refund.
        if (wasConfirmed)
        {
            var payments = await _db.Payments
                .Where(p => p.ReservationId == id && p.Status == PaymentService.Received && !p.IsRefunded)
                .ToListAsync(ct);
            foreach (var payment in payments)
            {
            RefundIntent.Queue(payment, "User cancelled the reservation.");
            }
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private async Task<List<TakenSeat>> TakenSeatsAsync(
        Guid showtimeId, IReadOnlyList<Guid> seatIds, CancellationToken ct) =>
        await _db.ReservationSeats
            .Where(rs => rs.ShowtimeId == showtimeId && rs.ReleasedAt == null && seatIds.Contains(rs.SeatId))
            .Select(rs => new TakenSeat(rs.SeatId, rs.Seat.Label))
            .ToListAsync(ct);

    private async Task<IActionResult> TakenConflictAsync(
        List<TakenSeat> taken, IReadOnlyList<Guid> requestedIds, Guid showtimeId, DateTime now, CancellationToken ct)
    {
        await RecordFailureAsync(BookingFailureReason.AlreadyTaken, showtimeId, requestedIds, now, ct);
        return Conflict(new
        {
            error = "One or more selected seats are already taken.",
            takenSeatIds = taken.Select(t => t.SeatId).ToList(),
            takenSeats = taken.Select(t => t.SeatLabel).ToList()
        });
    }

    /// <summary>U13: persist an already_taken attempt for the Sprint 8 report.</summary>
    private async Task RecordFailureAsync(
        BookingFailureReason reason, Guid showtimeId, IReadOnlyList<Guid> seatIds, DateTime now, CancellationToken ct)
    {
        var labels = await _db.Seats.Where(s => seatIds.Contains(s.Id)).Select(s => s.Label).ToListAsync(ct);
        _db.BookingAttempts.Add(new BookingAttempt
        {
            UserId = CurrentUserId,
            ShowtimeId = showtimeId,
            Reason = reason,
            SeatLabels = string.Join(", ", labels),
            AttemptedAt = now
        });
        await _db.SaveChangesAsync(ct);
    }

    private static IQueryable<ReservationResponse> Project(IQueryable<Reservation> source) =>
        source.Select(r => new ReservationResponse(
            r.Id,
            r.ShowtimeId,
            r.Showtime.StartTime,
            r.Showtime.Movie.Title,
            r.Showtime.Hall.CinemaId,
            r.Showtime.Hall.Cinema.Name,
            r.Showtime.HallId,
            r.Showtime.Hall.Name,
            r.Status,
            r.CreatedAt,
            r.ExpiresAt,
            r.Seats.Sum(s => s.PriceLocked),
            r.Showtime.Currency,
            r.Seats
                .OrderBy(s => s.Seat.Label)
                .Select(s => new ReservationSeatResponse(s.SeatId, s.Seat.Label, s.PriceLocked, s.ReleasedAt != null))
                .ToList()));

    private sealed record TakenSeat(Guid SeatId, string SeatLabel);
}
