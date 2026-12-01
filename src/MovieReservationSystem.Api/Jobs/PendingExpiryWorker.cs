using MovieReservationSystem.Infrastructure.Concurrency;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Jobs;

/// <summary>
/// C25/C26/D6: unpaid Pending reservations expire after their 10-minute hold and
/// release their seats (the same release mark used by the filtered unique index).
/// The conditional UPDATE is atomic against a concurrent payment confirmation.
/// </summary>
public sealed class PendingExpiryWorker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<PendingExpiryWorker> _logger;

    public PendingExpiryWorker(IServiceScopeFactory scopes, ILogger<PendingExpiryWorker> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ExpireOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Pending reservation expiry sweep failed.");
            }
        }
    }

    private async Task ExpireOnceAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MovieReservationDbContext>();

        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await BookingLock.AcquireAsync(db, ct);

        // Only rows still Pending and actually due are changed — a payment that
        // confirmed in the same instant cannot be overwritten (U3/C26).
        var affected = await db.Reservations
            .Where(r => r.Status == ReservationStatus.Pending && r.ExpiresAt <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Expired), ct);
        if (affected == 0) return;

        var reservations = await db.Reservations
            .Include(r => r.Seats)
            .Where(r => r.Status == ReservationStatus.Expired
                        && r.ExpiresAt <= now
                        && r.Seats.Any(s => s.ReleasedAt == null))
            .ToListAsync(ct);

        var ids = reservations.Select(r => r.Id).ToList();
        var alreadyLogged = (await db.BookingAttempts
                .Where(ba => ba.ReservationId.HasValue
                             && ids.Contains(ba.ReservationId.Value)
                             && ba.Reason == BookingFailureReason.PendingExpired)
                .Select(ba => ba.ReservationId!.Value)
                .ToListAsync(ct))
            .ToHashSet();

        foreach (var reservation in reservations)
        {
            foreach (var seat in reservation.Seats.Where(s => s.ReleasedAt is null))
                seat.ReleasedAt = now;

            if (!alreadyLogged.Contains(reservation.Id))
            {
                var seatIds = reservation.Seats.Select(s => s.SeatId).ToList();
                var labels = await db.Seats
                    .Where(s => seatIds.Contains(s.Id))
                    .Select(s => s.Label)
                    .ToListAsync(ct);
                db.BookingAttempts.Add(new BookingAttempt
                {
                    UserId = reservation.UserId,
                    ShowtimeId = reservation.ShowtimeId,
                    ReservationId = reservation.Id,
                    Reason = BookingFailureReason.PendingExpired,
                    SeatLabels = string.Join(", ", labels),
                    AttemptedAt = now
                });
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        _logger.LogInformation("Expired {Count} pending reservation(s); seats released.", affected);
    }
}
