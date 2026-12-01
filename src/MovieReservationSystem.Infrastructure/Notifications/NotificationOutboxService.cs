using System.Text.Json;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Infrastructure.Notifications;

/// <summary>
/// C36: queues notifications in the same transaction as the change that caused them.
/// Delivery is asynchronous (see NotificationDeliveryWorker); the JSON payload keeps
/// structured context for later inspection without a separate table.
/// </summary>
public sealed class NotificationOutboxService
{
    public const string UserShowtimeCancelled = "UserShowtimeCancelled";
    public const string UserShowtimeRescheduled = "UserShowtimeRescheduled";
    public const string AdminShowtimeRescheduled = "AdminShowtimeRescheduled";

    private readonly MovieReservationDbContext _db;
    public NotificationOutboxService(MovieReservationDbContext db) => _db = db;

    public void Enqueue(string type, string recipient, string subject, string body, object? context = null) =>
        _db.NotificationOutboxes.Add(new NotificationOutbox
        {
            Type = type,
            Recipient = recipient.Trim(),
            Subject = subject,
            Body = body,
            Payload = context is null ? string.Empty : JsonSerializer.Serialize(context),
            Status = "Pending",
            CreatedAt = DateTime.UtcNow
        });

    public void EnqueueUserShowtimeCancelled(
        string email, Guid showtimeId, string movieTitle, string cinemaName, string hallName,
        DateTime startTime, int reservationCount) =>
        Enqueue(
            UserShowtimeCancelled,
            email,
            $"Showtime cancelled: {movieTitle}",
            $"Your showtime for '{movieTitle}' at {cinemaName} / {hallName} on {startTime:u} has been " +
            $"cancelled by the cinema. {reservationCount} reservation(s) are now marked " +
            "ShowtimeCancelled and any paid booking has been queued for refund. You can book another showtime.",
            new { showtimeId, movieTitle, cinemaName, hallName, startTime, reservationCount });

    public void EnqueueUserShowtimeRescheduled(
        string email, Guid showtimeId, string movieTitle, string cinemaName, string hallName,
        DateTime oldStart, DateTime newStart) =>
        Enqueue(
            UserShowtimeRescheduled,
            email,
            $"Showtime moved: {movieTitle}",
            $"Your showtime for '{movieTitle}' at {cinemaName} / {hallName} has moved from " +
            $"{oldStart:u} to {newStart:u}. Your reservation stays valid at the new time; " +
            "you may cancel it if you prefer another showtime.",
            new { showtimeId, movieTitle, cinemaName, hallName, oldStart, newStart });

    public void EnqueueAdminShowtimeRescheduled(
        string email, string movieTitle, int oldDuration, int newDuration,
        IReadOnlyList<string> affectedShowtimes) =>
        Enqueue(
            AdminShowtimeRescheduled,
            email,
            $"Auto-reschedule review: {movieTitle}",
            $"Changing '{movieTitle}' from {oldDuration} to {newDuration} minute(s) automatically " +
            $"shifted {affectedShowtimes.Count} showtime(s):\n" + string.Join("\n", affectedShowtimes),
            new { movieTitle, oldDuration, newDuration, affectedShowtimes });
}
