using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Infrastructure;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Jobs;

/// <summary>
/// C36: drains the notification outbox through SMTP. Rows stay untouched when no SMTP
/// host is configured, so phase-1 dev environments keep the queued messages for review.
/// </summary>
public sealed class NotificationDeliveryWorker : BackgroundService
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<NotificationDeliveryWorker> _logger;

    public NotificationDeliveryWorker(IServiceScopeFactory scopes, ILogger<NotificationDeliveryWorker> logger)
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
                await DeliverOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Notification delivery sweep failed.");
            }
        }
    }

    private async Task DeliverOnceAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<EmailSender>();
        if (!sender.Configured) return;

        var db = scope.ServiceProvider.GetRequiredService<MovieReservationDbContext>();
        var due = await db.NotificationOutboxes
            .Where(n => n.Status == "Pending" && n.Attempts < MaxAttempts)
            .OrderBy(n => n.CreatedAt)
            .Take(20)
            .ToListAsync(ct);
        if (due.Count == 0) return;

        var now = DateTime.UtcNow;
        foreach (var notification in due)
        {
            try
            {
                await sender.SendAsync(notification.Recipient, notification.Subject, notification.Body, ct);
                notification.Status = "Sent";
                notification.ProcessedAt = now;
                notification.LastError = null;
            }
            catch (Exception ex)
            {
                notification.Attempts++;
                notification.LastError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                if (notification.Attempts >= MaxAttempts) notification.Status = "Failed";
                _logger.LogWarning("Notification {Id} delivery attempt {Attempt} failed: {Error}",
                    notification.Id, notification.Attempts, notification.LastError);
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
