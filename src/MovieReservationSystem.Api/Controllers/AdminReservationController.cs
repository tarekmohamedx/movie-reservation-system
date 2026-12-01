using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[Route("admin/reservations")]
[Authorize(Roles = "Admin")]
public class AdminReservationController : ControllerBase
{
    private readonly MovieReservationDbContext _db;
    public AdminReservationController(MovieReservationDbContext db) => _db = db;

    /// <summary>C11: admin view of all reservations, with optional filters.</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] ReservationStatus? status,
        [FromQuery] Guid? userId,
        [FromQuery] Guid? showtimeId,
        [FromQuery] Guid? movieId,
        [FromQuery] DateTime? date,
        CancellationToken ct)
    {
        var query = _db.Reservations
            .Include(r => r.User)
            .Include(r => r.Showtime).ThenInclude(s => s.Movie)
            .Include(r => r.Showtime).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
            .Include(r => r.Seats).ThenInclude(rs => rs.Seat)
            .AsQueryable();

        if (status.HasValue) query = query.Where(r => r.Status == status.Value);
        if (userId.HasValue) query = query.Where(r => r.UserId == userId.Value);
        if (showtimeId.HasValue) query = query.Where(r => r.ShowtimeId == showtimeId.Value);
        if (movieId.HasValue) query = query.Where(r => r.Showtime.MovieId == movieId.Value);
        if (date.HasValue)
        {
            var (from, to) = MovieReservationSystem.Core.Services.CinemaClock.UtcDay(date.Value);
            query = query.Where(r => r.Showtime.StartTime >= from && r.Showtime.StartTime < to);
        }

        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new AdminReservationResponse(
                r.Id,
                r.UserId,
                r.User.Username,
                r.User.Email,
                r.ShowtimeId,
                r.Showtime.StartTime,
                r.Showtime.Movie.Title,
                r.Showtime.Hall.CinemaId,
                r.Showtime.Hall.Cinema.Name,
                r.Showtime.HallId,
                r.Showtime.Hall.Name,
                r.Status,
                r.CreatedAt,
                r.ExpiresAt,
                r.Seats.Sum(s => s.PriceLocked),
                r.Showtime.Currency,
                r.Seats.OrderBy(s => s.Seat.Label)
                    .Select(s => new ReservationSeatResponse(s.SeatId, s.Seat.Label, s.PriceLocked, s.ReleasedAt != null))
                    .ToList()))
            .ToListAsync(ct);

        return Ok(items);
    }
}