namespace MovieReservationSystem.Core.Entities;

public class Reservation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid ShowtimeId { get; set; }
    public Showtime Showtime { get; set; } = null!;
    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
    public ICollection<ReservationSeat> Seats { get; set; } = new List<ReservationSeat>();
}