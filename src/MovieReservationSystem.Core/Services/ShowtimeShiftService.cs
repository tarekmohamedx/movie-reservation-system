using MovieReservationSystem.Core.Entities;

namespace MovieReservationSystem.Core.Services;

/// <summary>C21/D10: the result of moving one showtime forward.</summary>
public sealed record ShowtimeShift(Showtime Showtime, DateTime OldStartTime, DateTime NewStartTime);

/// <summary>
/// Plans the automatic reschedule after a movie-duration change (C21). Only showtimes
/// that start in the future are moved; each hall is processed in start-time order and a
/// moved showtime pushes later ones using its own movie's D10 block (duration + 25 min).
/// Reservations need no rewriting: they follow the showtime by Id (C21/C33).
/// </summary>
public static class ShowtimeShiftService
{
    public static (bool Ok, string? Error, List<ShowtimeShift> Shifts) Plan(
        IEnumerable<Showtime> hallShowtimes,
        DateTime nowUtc,
        Func<Guid, Guid, MovieAvailability?> availabilityFor)
    {
        var shifts = new List<ShowtimeShift>();

        foreach (var hall in hallShowtimes.GroupBy(s => s.HallId))
        {
            DateTime? previousBlockEnd = null;
            foreach (var showtime in hall.OrderBy(s => s.StartTime))
            {
                var blockEnd = showtime.StartTime
                    .AddMinutes(showtime.Movie.DurationMinutes + ShowtimeService.BreakMinutes);

                if (showtime.StartTime > nowUtc
                    && previousBlockEnd is not null
                    && showtime.StartTime < previousBlockEnd.Value)
                {
                    var newStart = previousBlockEnd.Value;
                    var availability = availabilityFor(showtime.MovieId, showtime.Hall.CinemaId);

                    // C17 still applies to auto-shifted showtimes: the start must remain
                    // inside the movie's availability window at that cinema.
                    if (availability is not null
                        && (newStart < availability.AvailableFrom || newStart > availability.AvailableUntil))
                        return (false,
                            $"Auto-shift would move '{showtime.Movie.Title}' outside its availability window at {showtime.Hall.Cinema?.Name ?? "this cinema"}.",
                            new List<ShowtimeShift>());

                    shifts.Add(new ShowtimeShift(showtime, showtime.StartTime, newStart));
                    showtime.StartTime = newStart;
                    blockEnd = newStart.AddMinutes(
                        showtime.Movie.DurationMinutes + ShowtimeService.BreakMinutes);
                }

                previousBlockEnd = blockEnd;
            }
        }

        return (true, null, shifts);
    }
}
