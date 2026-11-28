namespace MovieReservationSystem.Core.Entities;

/// <summary>
/// Failed booking attempt for the C35 report (U13: include "already_taken").
/// Recorded when a user tries to take a seat that is already held.
/// </summary>
public class BookingAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid ShowtimeId { get; set; }
    public Showtime Showtime { get; set; } = null!;
    public Guid? ReservationId { get; set; }
    public BookingFailureReason Reason { get; set; }
    public string SeatLabels { get; set; } = string.Empty;
    public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;
}

public enum BookingFailureReason
{
    AlreadyTaken = 0,
    Unavailable = 1,
    ShowtimeClosed = 2,
    PaymentFailed = 3,
    PendingExpired = 4
}
