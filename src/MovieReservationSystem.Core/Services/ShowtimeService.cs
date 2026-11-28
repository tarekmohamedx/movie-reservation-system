using MovieReservationSystem.Core.Entities;

namespace MovieReservationSystem.Core.Services;

/// <summary>
/// Showtime scheduling helpers (C18, C20, D10).
/// A showtime occupies the hall for <c>movie duration + 10 min internal break
/// + 15 min post-show break</c> = duration + 25 min. Two showtimes conflict when
/// their occupied blocks overlap.
/// </summary>
public static class ShowtimeService
{
    /// <summary>10 min internal break + 15 min post-show break (C19).</summary>
    public const int BreakMinutes = 25;

    /// <summary>End of the hall-occupancy block for a showtime (D10).</summary>
    public static DateTime BlockEnd(Showtime showtime) =>
        showtime.StartTime.AddMinutes(showtime.Movie.DurationMinutes + BreakMinutes);

    /// <summary>True if two showtimes' occupied blocks overlap (C20).</summary>
    public static bool BlocksOverlap(Showtime a, Showtime b)
    {
        var aEnd = BlockEnd(a);
        var bEnd = BlockEnd(b);
        return a.StartTime < bEnd && b.StartTime < aEnd;
    }

    /// <summary>
    /// Validates a candidate showtime against the rules in C17, C18, C20 and D10.
    /// Returns (true, null) when valid.
    /// </summary>
    public static (bool Ok, string? Error) ValidateNewShowtime(
        Movie movie,
        Hall hall,
        MovieAvailability? availability,
        DateTime startTime,
        decimal price,
        string currency,
        IEnumerable<Showtime> existingInHall)
    {
        if (movie.IsDeleted)
            return (false, "Movie not found.");

        if (price <= 0)
            return (false, "Price must be greater than 0.");

        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            return (false, "Currency must be a 3-letter code (e.g. EGP).");

        if (availability is null)
            return (false, "Movie is not available at this cinema.");

        if (startTime < availability.AvailableFrom || startTime > availability.AvailableUntil)
            return (false, "Showtime start is outside the movie's availability window.");

        var candidate = new Showtime { StartTime = startTime, Movie = movie };
        foreach (var existing in existingInHall)
        {
            if (BlocksOverlap(candidate, existing))
                return (false, "Showtime conflicts with an existing showtime in this hall (overlapping time or missing breaks).");
        }

        return (true, null);
    }
}
