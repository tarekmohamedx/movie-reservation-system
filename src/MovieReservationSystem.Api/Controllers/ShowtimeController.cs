using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[Route("showtimes")]
public class ShowtimeController : ControllerBase
{
    private readonly MovieReservationDbContext _db;

    public ShowtimeController(MovieReservationDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? movieId,
        [FromQuery] Guid? hallId,
        [FromQuery] DateTime? date,
        CancellationToken ct)
    {
        var query = _db.Showtimes
            .Include(s => s.Movie)
            .Include(s => s.Hall).ThenInclude(h => h.Cinema)
            .AsQueryable();

        if (movieId is not null) query = query.Where(s => s.MovieId == movieId);
        if (hallId is not null) query = query.Where(s => s.HallId == hallId);
        if (date is not null) query = query.Where(s => s.StartTime.Date == date.Value.Date);

        var showtimes = await query
            .OrderBy(s => s.StartTime)
            .Select(s => new ShowtimeResponse(
                s.Id, s.MovieId, s.Movie.Title, s.HallId, s.Hall.Name,
                s.Hall.CinemaId, s.Hall.Cinema.Name, s.StartTime, s.Price, s.Currency, s.CreatedAt))
            .ToListAsync(ct);

        return Ok(showtimes);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var showtime = await _db.Showtimes
            .Where(s => s.Id == id)
            .Include(s => s.Movie)
            .Include(s => s.Hall).ThenInclude(h => h.Cinema)
            .Select(s => new ShowtimeResponse(
                s.Id, s.MovieId, s.Movie.Title, s.HallId, s.Hall.Name,
                s.Hall.CinemaId, s.Hall.Cinema.Name, s.StartTime, s.Price, s.Currency, s.CreatedAt))
            .FirstOrDefaultAsync(ct);

        return showtime is null
            ? NotFound(new { error = "Showtime not found." })
            : Ok(showtime);
    }

    /// <summary>C9/C12/D9: every hall seat with its availability for this showtime.</summary>
    [HttpGet("{id:guid}/seats")]
    public async Task<IActionResult> Seats(Guid id, CancellationToken ct)
    {
        var showtime = await _db.Showtimes.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        if (showtime is null) return NotFound(new { error = "Showtime not found." });

        var seats = await _db.Seats
            .Where(s => s.HallId == showtime.HallId)
            .ToListAsync(ct);
        var taken = (await _db.ReservationSeats
                .Where(rs => rs.ShowtimeId == id && rs.ReleasedAt == null)
                .Select(rs => rs.SeatId)
                .ToListAsync(ct))
            .ToHashSet();

        return Ok(new
        {
            showtimeId = id,
            hallId = showtime.HallId,
            capacity = seats.Count,
            available = seats.Count - taken.Count,
            seats = SeatAvailabilityService.Build(seats, taken)
        });
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] ShowtimeCreateRequest request, CancellationToken ct)
    {
        var movie = await _db.Movies.FirstOrDefaultAsync(m => m.Id == request.MovieId, ct);
        if (movie is null) return NotFound(new { error = "Movie not found." });

        var hall = await _db.Halls
            .Include(h => h.Cinema)
            .FirstOrDefaultAsync(h => h.Id == request.HallId, ct);
        if (hall is null) return NotFound(new { error = "Hall not found." });

        var availability = await _db.MovieAvailabilities
            .FirstOrDefaultAsync(a => a.MovieId == movie.Id && a.CinemaId == hall.CinemaId, ct);

        var existing = await _db.Showtimes
            .Where(s => s.HallId == hall.Id)
            .Include(s => s.Movie)
            .ToListAsync(ct);

        var currency = string.IsNullOrWhiteSpace(request.Currency) ? "EGP" : request.Currency.Trim().ToUpperInvariant();

        var (ok, error) = ShowtimeService.ValidateNewShowtime(
            movie, hall, availability, request.StartTime, request.Price, currency, existing);

        if (!ok) return BadRequest(new { error });

        var showtime = new Showtime
        {
            MovieId = movie.Id,
            HallId = hall.Id,
            StartTime = request.StartTime,
            Price = request.Price,
            Currency = currency
        };

        _db.Showtimes.Add(showtime);
        await _db.SaveChangesAsync(ct);

        var created = await _db.Showtimes
            .Where(s => s.Id == showtime.Id)
            .Include(s => s.Movie)
            .Include(s => s.Hall).ThenInclude(h => h.Cinema)
            .Select(s => new ShowtimeResponse(
                s.Id, s.MovieId, s.Movie.Title, s.HallId, s.Hall.Name,
                s.Hall.CinemaId, s.Hall.Cinema.Name, s.StartTime, s.Price, s.Currency, s.CreatedAt))
            .FirstAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = showtime.Id }, created);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var showtime = await _db.Showtimes.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (showtime is null) return NotFound(new { error = "Showtime not found." });

        if (await _db.Reservations.AnyAsync(r => r.ShowtimeId == id, ct))
            return BadRequest(new { error = "Cannot delete a showtime that has reservations. Cancel it via the admin flow instead." });

        _db.Showtimes.Remove(showtime);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
