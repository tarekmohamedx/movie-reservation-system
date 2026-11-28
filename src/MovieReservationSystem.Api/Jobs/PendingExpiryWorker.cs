using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Jobs;

/// <summary>
/// C25/C26/D6: unpaid Pending reservations expire after their 10-minute hold and
/// release their seats (the same release mark used by the filtered unique index).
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
        var expired = await db.Reservations
            .Include(r => r.Seats)
            .Where(r => r.Status == ReservationStatus.Pending && r.ExpiresAt <= now)
            .ToListAsync(ct);
        if (expired.Count == 0) return;

        foreach (var reservation in expired)
        {
            reservation.Status = ReservationStatus.Expired;
            foreach (var seat in reservation.Seats.Where(s => s.ReleasedAt is null))
                seat.ReleasedAt = now;
        }

        await db.SaveChangesAsync(ct);
        _logger.LogInformation("Expired {Count} pending reservation(s); seats released.", expired.Count);
    }
}
