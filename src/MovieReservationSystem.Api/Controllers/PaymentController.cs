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
[Route("payments")]
[Authorize]
public class PaymentController : ControllerBase
{
    private readonly MovieReservationDbContext _db;

    public PaymentController(MovieReservationDbContext db) => _db = db;

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>C28: payment details for a ticket (owner or admin).</summary>
    [HttpGet("{reservationId:guid}")]
    public async Task<IActionResult> Get(Guid reservationId, CancellationToken ct)
    {
        var userId = CurrentUserId;
        var isAdmin = User.IsInRole("Admin");
        var reservation = await _db.Reservations
            .Where(r => r.Id == reservationId && (r.UserId == userId || isAdmin))
            .Select(r => r.Id)
            .FirstOrDefaultAsync(ct);
        if (reservation == Guid.Empty) return NotFound(new { error = "Reservation not found." });

        var payments = await _db.Payments
            .Where(p => p.ReservationId == reservationId)
            .OrderByDescending(p => p.ReceivedAt)
            .Select(p => Project(p))
            .ToListAsync(ct);

        return Ok(payments);
    }

    /// <summary>
    /// U3/U10 phase 1: an admin records an offline receipt; only then is the reservation
    /// promoted from Pending to Confirmed. Conditional updates keep this safe against
    /// the expiry worker.
    /// </summary>
    [HttpPost("{reservationId:guid}/receive")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Receive(
        Guid reservationId, [FromBody] PaymentReceiveRequest request, CancellationToken ct)
    {
        var (ok, error) = PaymentService.ValidateReceipt(request.ReceiptNumber, request.Amount);
        if (!ok) return BadRequest(new { error });

        var currency = string.IsNullOrWhiteSpace(request.Currency)
            ? null
            : request.Currency.Trim().ToUpperInvariant();
        if (currency is not null && currency.Length != 3)
            return BadRequest(new { error = "Currency must be a 3-letter code (e.g. EGP)." });

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var reservation = await _db.Reservations
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == reservationId, ct);
        if (reservation is null) return NotFound(new { error = "Reservation not found." });

        var now = DateTime.UtcNow;
        if (reservation.Status == ReservationStatus.Confirmed)
            return Conflict(new { error = "Reservation is already confirmed." });
        if (reservation.Status == ReservationStatus.Expired
            || (reservation.Status == ReservationStatus.Pending
                && !PaymentService.HoldStillValid(reservation.ExpiresAt, now)))
        {
            await ExpireIfPendingAsync(reservationId, now, ct);
            await tx.CommitAsync(ct);
            return Conflict(new { error = "The 10-minute hold expired; seats were released." });
        }
        if (reservation.Status != ReservationStatus.Pending)
            return BadRequest(new { error = $"Cannot confirm a {reservation.Status} reservation." });

        // Atomic conditional UPDATE: if the expiry worker won the race, this affects 0 rows.
        var updated = await _db.Reservations
            .Where(r => r.Id == reservationId && r.Status == ReservationStatus.Pending && r.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Confirmed), ct);
        if (updated == 0)
        {
            await tx.RollbackAsync(ct);
            return Conflict(new { error = "The hold is no longer active. Refresh the reservation." });
        }

        currency ??= await _db.Showtimes
            .Where(s => s.Id == reservation.ShowtimeId)
            .Select(s => s.Currency)
            .FirstAsync(ct);

        var payment = new Payment
        {
            ReservationId = reservationId,
            Amount = request.Amount,
            Currency = currency,
            Status = PaymentService.Received,
            ReceiptNumber = request.ReceiptNumber.Trim(),
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            RecordedByUserId = CurrentUserId,
            ReceivedAt = now
        };
        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return CreatedAtAction(nameof(Get), new { reservationId }, Project(payment));
    }

    /// <summary>
    /// C26: a failed payment expires the reservation and releases its seats (D6);
    /// the failure is kept for the C35/U13 report.
    /// </summary>
    [HttpPost("{reservationId:guid}/fail")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Fail(
        Guid reservationId, [FromBody] PaymentFailRequest request, CancellationToken ct)
    {
        var (ok, error) = PaymentService.ValidateFailure(request.Reason);
        if (!ok) return BadRequest(new { error });

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var reservation = await _db.Reservations
            .Include(r => r.Seats)
            .FirstOrDefaultAsync(r => r.Id == reservationId, ct);
        if (reservation is null) return NotFound(new { error = "Reservation not found." });
        if (reservation.Status != ReservationStatus.Pending)
            return BadRequest(new { error = $"Only a Pending reservation can fail payment (status: {reservation.Status})." });

        var now = DateTime.UtcNow;
        var updated = await _db.Reservations
            .Where(r => r.Id == reservationId && r.Status == ReservationStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Expired), ct);
        if (updated == 0)
        {
            await tx.RollbackAsync(ct);
            return Conflict(new { error = "The reservation status changed. Refresh and retry." });
        }

        ReleaseSeats(reservation, now);
        var payment = new Payment
        {
            ReservationId = reservationId,
            Amount = reservation.Seats.Sum(s => s.PriceLocked),
            Currency = await _db.Showtimes
                .Where(s => s.Id == reservation.ShowtimeId)
                .Select(s => s.Currency)
                .FirstAsync(ct),
            Status = PaymentService.Failed,
            FailureReason = request.Reason.Trim(),
            RecordedByUserId = CurrentUserId,
            ReceivedAt = now
        };
        _db.Payments.Add(payment);
        await RecordAttemptAsync(reservation, BookingFailureReason.PaymentFailed, now, ct);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Ok(Project(payment));
    }

    /// <summary>Used when a receive request arrives just after the hold expired.</summary>
    private async Task ExpireIfPendingAsync(Guid reservationId, DateTime now, CancellationToken ct)
    {
        var affected = await _db.Reservations
            .Where(r => r.Id == reservationId && r.Status == ReservationStatus.Pending && r.ExpiresAt <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Expired), ct);
        if (affected == 0) return;

        var reservation = await _db.Reservations
            .Include(r => r.Seats)
            .FirstAsync(r => r.Id == reservationId, ct);
        ReleaseSeats(reservation, now);
        if (!await _db.BookingAttempts.AnyAsync(
                ba => ba.ReservationId == reservationId && ba.Reason == BookingFailureReason.PendingExpired, ct))
            await RecordAttemptAsync(reservation, BookingFailureReason.PendingExpired, now, ct);

        await _db.SaveChangesAsync(ct);
    }

    private static void ReleaseSeats(Reservation reservation, DateTime now)
    {
        foreach (var seat in reservation.Seats.Where(s => s.ReleasedAt is null))
            seat.ReleasedAt = now;
    }

    private async Task RecordAttemptAsync(
        Reservation reservation, BookingFailureReason reason, DateTime now, CancellationToken ct)
    {
        var seatIds = reservation.Seats.Select(s => s.SeatId).ToList();
        var labels = await _db.Seats.Where(s => seatIds.Contains(s.Id)).Select(s => s.Label).ToListAsync(ct);
        _db.BookingAttempts.Add(new BookingAttempt
        {
            UserId = reservation.UserId,
            ShowtimeId = reservation.ShowtimeId,
            ReservationId = reservation.Id,
            Reason = reason,
            SeatLabels = string.Join(", ", labels),
            AttemptedAt = now
        });
    }

    private static PaymentResponse Project(Payment p) => new(
        p.Id, p.ReservationId, p.Amount, p.Currency, p.Status,
        p.ReceiptNumber, p.FailureReason, p.ReceivedAt,
        p.IsRefunded, p.RefundedAmount, p.RefundedAt);
}
