namespace MovieReservationSystem.Core.Entities;

public class Cinema
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<Hall> Halls { get; set; } = new List<Hall>();
    public ICollection<MovieAvailability> MovieAvailabilities { get; set; } = new List<MovieAvailability>();
}