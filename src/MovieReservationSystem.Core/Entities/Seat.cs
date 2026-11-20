namespace MovieReservationSystem.Core.Entities;

public class Seat
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HallId { get; set; }
    public Hall Hall { get; set; } = null!;
    public string Row { get; set; } = string.Empty; // e.g. "A"
    public int Number { get; set; }
    public string Label { get; set; } = string.Empty; // e.g. "A3"
}