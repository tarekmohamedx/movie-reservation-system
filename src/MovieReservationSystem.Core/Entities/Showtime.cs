namespace MovieReservationSystem.Core.Entities;

public class Showtime
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MovieId { get; set; }
    public Movie Movie { get; set; } = null!;
    public Guid HallId { get; set; }
    public Hall Hall { get; set; } = null!;
    public DateTime StartTime { get; set; }
    // Price locked-in at booking (C29); currency per user decision (on Showtime).
    public decimal Price { get; set; }
    public string Currency { get; set; } = "EGP";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}