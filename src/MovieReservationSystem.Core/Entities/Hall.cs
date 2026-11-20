namespace MovieReservationSystem.Core.Entities;

public class Hall
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CinemaId { get; set; }
    public Cinema Cinema { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    // Comma-separated seat counts per row, e.g. "8,10,8" (C14).
    public string RowSizes { get; set; } = string.Empty;
    public ICollection<Seat> Seats { get; set; } = new List<Seat>();
}