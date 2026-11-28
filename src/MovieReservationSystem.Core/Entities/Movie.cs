namespace MovieReservationSystem.Core.Entities;

public class Movie
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string PosterUrl { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public DateTime? ReleaseDate { get; set; }
    public bool IsDeleted { get; set; } = false; // C22 soft delete
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<MovieGenre> MovieGenres { get; set; } = new List<MovieGenre>();
    public ICollection<MovieAvailability> Availabilities { get; set; } = new List<MovieAvailability>();
    public ICollection<Showtime> Showtimes { get; set; } = new List<Showtime>();
}