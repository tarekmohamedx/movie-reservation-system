namespace MovieReservationSystem.Core.Entities;

/// <summary>
/// Per-cinema availability window for a movie (C17). A showtime only needs to START
/// inside the window; it may end after <see cref="AvailableUntil"/>.
/// </summary>
public class MovieAvailability
{
    public Guid MovieId { get; set; }
    public Movie Movie { get; set; } = null!;
    public Guid CinemaId { get; set; }
    public Cinema Cinema { get; set; } = null!;
    public DateTime AvailableFrom { get; set; }
    public DateTime AvailableUntil { get; set; }
}
