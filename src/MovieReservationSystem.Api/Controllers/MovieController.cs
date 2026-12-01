using MovieReservationSystem.Infrastructure.Concurrency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure.External;
using MovieReservationSystem.Infrastructure.Notifications;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[Route("movies")]
public class MovieController : ControllerBase
{
    private readonly MovieReservationDbContext _db;
    private readonly TmdbClient _tmdb;
    private readonly NotificationOutboxService _notifications;

    public MovieController(MovieReservationDbContext db, TmdbClient tmdb, NotificationOutboxService notifications)
    {
        _db = db;
        _tmdb = tmdb;
        _notifications = notifications;
    }

    /// <summary>
    /// C8: browse movies, optionally with their showtimes for one Cairo calendar date
    /// (e.g. <c>GET /movies?date=2026-12-01</c>).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateTime? date, CancellationToken ct)
    {
        var query = _db.Movies.Where(m => !m.IsDeleted);
        DateTime? dayStart = null;
        DateTime? dayEnd = null;
        if (date is not null)
        {
            (dayStart, dayEnd) = CinemaClock.UtcDay(date.Value);
            var from = dayStart.Value;
            var to = dayEnd.Value;
            query = query.Where(m => m.Showtimes.Any(s => s.StartTime >= from && s.StartTime < to));
        }

        var movies = await Project(query.OrderByDescending(m => m.CreatedAt)).ToListAsync(ct);
        if (dayStart is not null && movies.Count > 0)
        {
            var ids = movies.Select(m => m.Id).ToList();
            var from = dayStart.Value;
            var to = dayEnd!.Value;
            var showtimes = await _db.Showtimes
                .Where(s => ids.Contains(s.MovieId) && s.StartTime >= from && s.StartTime < to)
                .Include(s => s.Hall).ThenInclude(h => h.Cinema)
                .OrderBy(s => s.StartTime)
                .ToListAsync(ct);

            var byMovie = showtimes.GroupBy(s => s.MovieId).ToDictionary(
                g => g.Key,
                g => g.Select(s => new ShowtimeSummaryResponse(
                    s.Id, s.StartTime, s.Price, s.Currency,
                    s.HallId, s.Hall.Name, s.Hall.CinemaId, s.Hall.Cinema.Name, s.IsCancelled)).ToList());

            movies = movies
                .Select(m => m with { Showtimes = byMovie.GetValueOrDefault(m.Id, new List<ShowtimeSummaryResponse>()) })
                .ToList();
        }

        return Ok(movies);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var movie = await Project(_db.Movies.Where(m => m.Id == id && !m.IsDeleted))
            .FirstOrDefaultAsync(ct);
        return movie is null
            ? NotFound(new { error = "Movie not found." })
            : Ok(movie);
    }

    /// <summary>TMDB search so an admin can pick a movie by name instead of id (C16).</summary>
    [HttpGet("tmdb/search")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SearchTmdb([FromQuery] string? query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query))
            return BadRequest(new { error = "A search query is required." });

        List<TmdbMovieDto> results;
        try
        {
            results = await _tmdb.SearchAsync(query.Trim(), ct);
        }
        catch (Exception)
        {
            return StatusCode(StatusCodes.Status502BadGateway,
                new { error = "External movie lookup unavailable. Try again later." });
        }

        var candidates = results.Select(r => new TmdbCandidate(
            r.Id, r.Title, ParseDate(r.ReleaseDate), r.Runtime, _tmdb.PosterUrl(r.PosterPath), r.GenreIds, r.Overview));

        return Ok(candidates);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] MovieCreateRequest request, CancellationToken ct)
    {
        TmdbMovieDto? external = null;
        if (request.TmdbId is not null)
        {
            try
            {
                external = await _tmdb.GetByIdAsync(request.TmdbId.Value, ct);
            }
            catch (Exception)
            {
                return StatusCode(StatusCodes.Status502BadGateway,
                    new { error = "External movie lookup unavailable. Try again later." });
            }

            if (external is null)
                return NotFound(new { error = $"TMDB movie {request.TmdbId} not found." });
        }

        // Admin-supplied values win over TMDB values (C16).
        var title = Clean(request.Title) ?? Clean(external?.Title);
        if (title is null)
            return BadRequest(new { error = "Title is required (or provide a valid tmdbId)." });
        if (title.Length > 200)
            return BadRequest(new { error = "Title cannot exceed 200 characters." });

        var description = Clean(request.Description) ?? Clean(external?.Overview) ?? string.Empty;
        if (description.Length > 4000)
            return BadRequest(new { error = "Description cannot exceed 4000 characters." });

        var posterUrl = Clean(request.PosterUrl)
            ?? (external is null ? null : Clean(_tmdb.PosterUrl(external.PosterPath)))
            ?? string.Empty;
        if (posterUrl.Length > 500)
            return BadRequest(new { error = "PosterUrl cannot exceed 500 characters." });

        var duration = request.DurationMinutes ?? external?.Runtime;
        if (duration is null or <= 0)
            return BadRequest(new { error = "DurationMinutes is required and must be greater than 0." });
        if (duration > 600)
            return BadRequest(new { error = "DurationMinutes cannot exceed 600." });

        var releaseDate = request.ReleaseDate ?? ParseDate(external?.ReleaseDate);

        var requestedGenres = request.Genres is { Count: > 0 }
            ? request.Genres
            : (external is null ? new List<string>() : TmdbGenres.ToNames(external.GenreIds));

        var (genresOk, genresError, genres) = await ResolveGenresAsync(requestedGenres, ct);
        if (!genresOk) return BadRequest(new { error = genresError });

        var (availabilityOk, availabilityError, availabilities) = await BuildAvailabilitiesAsync(request.Availability, ct);
        if (!availabilityOk) return BadRequest(new { error = availabilityError });

        var movie = new Movie
        {
            Title = title,
            Description = description,
            PosterUrl = posterUrl,
            DurationMinutes = duration.Value,
            ReleaseDate = releaseDate
        };
        foreach (var genre in genres)
            movie.MovieGenres.Add(new MovieGenre { Genre = genre });
        foreach (var availability in availabilities)
            movie.Availabilities.Add(availability);

        _db.Movies.Add(movie);
        await _db.SaveChangesAsync(ct);

        var created = await Project(_db.Movies.Where(m => m.Id == movie.Id)).FirstAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = movie.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] MovieUpdateRequest request, CancellationToken ct)
    {
        var movie = await _db.Movies
            .Include(m => m.MovieGenres)
            .Include(m => m.Availabilities)
            .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted, ct);
        if (movie is null) return NotFound(new { error = "Movie not found." });

        var now = DateTime.UtcNow;
        var hasOtherChanges = request.Title is not null || request.Description is not null
            || request.PosterUrl is not null || request.ReleaseDate is not null
            || request.Genres is not null || request.Availability is not null;
        var durationChanged = request.DurationMinutes is not null
                              && request.DurationMinutes.Value != movie.DurationMinutes;

        // U5: direct edits with active bookings are blocked. The duration change is the
        // approved C21 reschedule path and is deliberately allowed (D18).
        var hasActiveBookings = await _db.Reservations.AnyAsync(
            r => (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
                 && r.Showtime.MovieId == id, ct);
        if (hasOtherChanges && hasActiveBookings)
            return BadRequest(new
            {
                error = "Cannot edit a movie with active bookings. Cancel those reservations first; " +
                        "duration changes use the auto-reschedule flow."
            });
        if (!hasOtherChanges && !durationChanged)
            return Ok(await Project(_db.Movies.Where(m => m.Id == id)).FirstAsync(ct));

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await BookingLock.AcquireAsync(_db, ct);
        var oldDuration = movie.DurationMinutes;

        if (request.Title is not null)
        {
            var title = Clean(request.Title);
            if (title is null) return BadRequest(new { error = "Title cannot be empty." });
            if (title.Length > 200) return BadRequest(new { error = "Title cannot exceed 200 characters." });
            movie.Title = title;
        }

        if (request.Description is not null)
        {
            if (request.Description.Length > 4000)
                return BadRequest(new { error = "Description cannot exceed 4000 characters." });
            movie.Description = request.Description.Trim();
        }

        if (request.PosterUrl is not null)
        {
            if (request.PosterUrl.Length > 500)
                return BadRequest(new { error = "PosterUrl cannot exceed 500 characters." });
            movie.PosterUrl = request.PosterUrl.Trim();
        }

        if (request.DurationMinutes is not null)
        {
            if (request.DurationMinutes is <= 0 or > 600)
                return BadRequest(new { error = "DurationMinutes must be between 1 and 600." });
            movie.DurationMinutes = request.DurationMinutes.Value;
        }

        if (request.ReleaseDate is not null)
            movie.ReleaseDate = request.ReleaseDate;

        if (request.Genres is not null)
        {
            var (ok, error, genres) = await ResolveGenresAsync(request.Genres, ct);
            if (!ok) return BadRequest(new { error });

            var wantedIds = genres.Select(g => g.Id).ToHashSet();
            foreach (var link in movie.MovieGenres.Where(mg => !wantedIds.Contains(mg.GenreId)).ToList())
                movie.MovieGenres.Remove(link);

            var existingIds = movie.MovieGenres.Select(mg => mg.GenreId).ToHashSet();
            foreach (var genre in genres.Where(g => !existingIds.Contains(g.Id)))
                movie.MovieGenres.Add(new MovieGenre { GenreId = genre.Id });
        }

        if (request.Availability is not null)
        {
            var (ok, error, availabilities) = await BuildAvailabilitiesAsync(request.Availability, ct);
            if (!ok) return BadRequest(new { error });

            var wanted = availabilities.ToDictionary(a => a.CinemaId);
            foreach (var existing in movie.Availabilities.ToList())
            {
                if (wanted.TryGetValue(existing.CinemaId, out var replacement))
                {
                    existing.AvailableFrom = replacement.AvailableFrom;
                    existing.AvailableUntil = replacement.AvailableUntil;
                    wanted.Remove(existing.CinemaId);
                }
                else
                {
                    movie.Availabilities.Remove(existing);
                }
            }

            foreach (var added in wanted.Values)
                movie.Availabilities.Add(added);
        }

        var shifted = new List<ShowtimeShiftResponse>();
        if (durationChanged)
        {
            var (ok, error, shifts) = await ApplyDurationChangeAsync(movie, oldDuration, now, ct);
            if (!ok) return BadRequest(new { error }); // nothing saved; the scope's transaction rolls back
            shifted = shifts;
        }

        movie.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var updated = await Project(_db.Movies.Where(m => m.Id == id)).FirstAsync(ct);
        return Ok(updated with { ShiftedShowtimes = shifted });
    }

    /// <summary>
    /// Soft delete (C22): the movie disappears from listings but past showtimes and history stay.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var movie = await _db.Movies.FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted, ct);
        if (movie is null) return NotFound(new { error = "Movie not found." });

        // U5: a movie with active bookings is not deleted; cancel/reschedule first (C22).
        if (await _db.Reservations.AnyAsync(
                r => (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
                     && r.Showtime.MovieId == id, ct))
            return BadRequest(new { error = "Cannot delete a movie with active bookings." });

        movie.IsDeleted = true;
        movie.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// C21/C36: recalculate showtimes in every hall used by this movie, queue user and
    /// admin notifications, and return the moves. Tracked showtimes are updated here;
    /// the caller persists everything in the same transaction.
    /// </summary>
    private async Task<(bool Ok, string? Error, List<ShowtimeShiftResponse> Shifts)> ApplyDurationChangeAsync(
        Movie movie, int oldDuration, DateTime now, CancellationToken ct)
    {
        var hallIds = await _db.Showtimes
            .Where(s => s.MovieId == movie.Id)
            .Select(s => s.HallId).Distinct().ToListAsync(ct);

        var hallShowtimes = hallIds.Count == 0
            ? new List<Showtime>()
            : await _db.Showtimes
                .Where(s => hallIds.Contains(s.HallId) && !s.IsCancelled)
                .Include(s => s.Movie)
                .Include(s => s.Hall).ThenInclude(h => h.Cinema)
                .ToListAsync(ct);

        var movieIds = hallShowtimes.Select(s => s.MovieId).Distinct().ToList();
        var availabilities = movieIds.Count == 0
            ? new List<MovieAvailability>()
            : await _db.MovieAvailabilities.Where(a => movieIds.Contains(a.MovieId)).ToListAsync(ct);

        var (ok, error, shifts) = ShowtimeShiftService.Plan(
            hallShowtimes, now,
            (movieId, cinemaId) =>
                availabilities.FirstOrDefault(a => a.MovieId == movieId && a.CinemaId == cinemaId));
        if (!ok) return (false, error, new List<ShowtimeShiftResponse>());

        var response = new List<ShowtimeShiftResponse>();
        foreach (var shift in shifts)
        {
            response.Add(new ShowtimeShiftResponse(shift.Showtime.Id, shift.OldStartTime, shift.NewStartTime));

            var userIds = await _db.Reservations
                .Where(r => r.ShowtimeId == shift.Showtime.Id
                            && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed))
                .Select(r => r.UserId).Distinct().ToListAsync(ct);
            if (userIds.Count == 0) continue;

            var emails = await _db.Users.Where(u => userIds.Contains(u.Id)).Select(u => u.Email).ToListAsync(ct);
            foreach (var email in emails)
                _notifications.EnqueueUserShowtimeRescheduled(
                    email, shift.Showtime.Id, shift.Showtime.Movie.Title,
                    shift.Showtime.Hall.Cinema.Name, shift.Showtime.Hall.Name,
                    shift.OldStartTime, shift.NewStartTime);
        }

        if (shifts.Count > 0)
        {
            var adminEmails = await _db.Users.Where(u => u.Role == Role.Admin).Select(u => u.Email).ToListAsync(ct);
            var lines = shifts.Select(s =>
                $"{s.Showtime.Movie.Title} at {s.Showtime.Hall.Cinema.Name}/{s.Showtime.Hall.Name}: " +
                $"{s.OldStartTime:u} -> {s.NewStartTime:u}").ToList();
            foreach (var email in adminEmails)
                _notifications.EnqueueAdminShowtimeRescheduled(
                    email, movie.Title, oldDuration, movie.DurationMinutes, lines);
        }

        return (true, null, response);
    }

    private static IQueryable<MovieResponse> Project(IQueryable<Movie> movies) =>
        movies.Select(m => new MovieResponse(
            m.Id,
            m.Title,
            m.Description,
            m.PosterUrl,
            m.DurationMinutes,
            m.ReleaseDate,
            m.MovieGenres.Select(mg => mg.Genre.Name).ToList(),
            m.Availabilities
                .Select(a => new MovieAvailabilityResponse(a.CinemaId, a.Cinema.Name, a.AvailableFrom, a.AvailableUntil))
                .ToList()));

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTime? ParseDate(string? value) =>
        DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal, out var parsed)
            ? parsed
            : null;

    /// <summary>Finds existing genres by name (case-insensitive) and creates the missing ones.</summary>
    private async Task<(bool Ok, string? Error, List<Genre> Genres)> ResolveGenresAsync(
        List<string>? names, CancellationToken ct)
    {
        var wanted = (names ?? new List<string>())
            .Select(Clean)
            .Where(n => n is not null)
            .Select(n => n!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (wanted.Count == 0) return (true, null, new List<Genre>());
        if (wanted.Count > 20) return (false, "A movie cannot have more than 20 genres.", new List<Genre>());

        var tooLong = wanted.FirstOrDefault(n => n.Length > 50);
        if (tooLong is not null)
            return (false, $"Genre '{tooLong}' exceeds 50 characters.", new List<Genre>());

        var known = await _db.Genres.ToListAsync(ct);
        var resolved = new List<Genre>();

        foreach (var name in wanted)
        {
            var existing = known.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                resolved.Add(existing);
                continue;
            }

            var created = new Genre { Name = name };
            _db.Genres.Add(created);
            known.Add(created);
            resolved.Add(created);
        }

        return (true, null, resolved);
    }

    /// <summary>Validates the required availability windows (C17).</summary>
    private async Task<(bool Ok, string? Error, List<MovieAvailability> Items)> BuildAvailabilitiesAsync(
        List<MovieAvailabilityRequest>? requests, CancellationToken ct)
    {
        if (requests is null || requests.Count == 0)
            return (false, "At least one availability window is required.", new List<MovieAvailability>());

        var items = new List<MovieAvailability>();
        foreach (var request in requests)
        {
            if (request.AvailableUntil <= request.AvailableFrom)
                return (false, "AvailableUntil must be after AvailableFrom.", new List<MovieAvailability>());

            if (items.Any(i => i.CinemaId == request.CinemaId))
                return (false, "Each cinema can appear only once in the availability list.", new List<MovieAvailability>());

            if (!await _db.Cinemas.AnyAsync(c => c.Id == request.CinemaId, ct))
                return (false, $"Cinema {request.CinemaId} not found.", new List<MovieAvailability>());

            items.Add(new MovieAvailability
            {
                CinemaId = request.CinemaId,
                AvailableFrom = request.AvailableFrom,
                AvailableUntil = request.AvailableUntil
            });
        }

        return (true, null, items);
    }
}
