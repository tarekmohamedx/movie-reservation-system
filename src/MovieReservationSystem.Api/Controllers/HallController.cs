using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
public class HallController : ControllerBase
{
    private readonly MovieReservationDbContext _db;

    public HallController(MovieReservationDbContext db) => _db = db;

    [HttpGet("cinemas/{cinemaId:guid}/halls")]
    public async Task<IActionResult> ListByCinema(Guid cinemaId, CancellationToken ct)
    {
        if (!await _db.Cinemas.AnyAsync(c => c.Id == cinemaId, ct))
            return NotFound(new { error = "Cinema not found." });

        var halls = await _db.Halls
            .Where(h => h.CinemaId == cinemaId)
            .OrderBy(h => h.Name)
            .Select(h => new { h.Id, h.CinemaId, h.Name, h.RowSizes, SeatCount = h.Seats.Count })
            .ToListAsync(ct);

        return Ok(halls);
    }

    [HttpGet("halls/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var hall = await _db.Halls
            .Where(h => h.Id == id)
            .Select(h => new
            {
                h.Id,
                h.CinemaId,
                Cinema = h.Cinema.Name,
                h.Name,
                h.RowSizes,
                Seats = h.Seats
                    .OrderBy(s => s.Row).ThenBy(s => s.Number)
                    .Select(s => new { s.Id, s.Row, s.Number, s.Label })
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        return hall is null
            ? NotFound(new { error = "Hall not found." })
            : Ok(hall);
    }

    [HttpPost("cinemas/{cinemaId:guid}/halls")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(Guid cinemaId, [FromBody] HallCreateRequest request, CancellationToken ct)
    {
        if (!await _db.Cinemas.AnyAsync(c => c.Id == cinemaId, ct))
            return NotFound(new { error = "Cinema not found." });

        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return BadRequest(new { error = "Name is required." });
        if (name.Length > 100)
            return BadRequest(new { error = "Name cannot exceed 100 characters." });

        if (await _db.Halls.AnyAsync(h => h.CinemaId == cinemaId && h.Name == name, ct))
            return Conflict(new { error = "A hall with this name already exists in this cinema." });

        var (ok, error, rowSizes, seats) = HallService.GenerateSeats(
            request.RowSizes, request.Rows, request.SeatsPerRow);
        if (!ok) return BadRequest(new { error });

        var hall = new Hall
        {
            CinemaId = cinemaId,
            Name = name,
            RowSizes = rowSizes,
            Seats = seats
        };

        _db.Halls.Add(hall);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = hall.Id }, new
        {
            hall.Id,
            hall.CinemaId,
            hall.Name,
            hall.RowSizes,
            SeatCount = seats.Count,
            FirstSeat = seats[0].Label,
            LastSeat = seats[^1].Label
        });
    }

    [HttpDelete("halls/{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var hall = await _db.Halls.FirstOrDefaultAsync(h => h.Id == id, ct);
        if (hall is null) return NotFound(new { error = "Hall not found." });

        if (await _db.Showtimes.AnyAsync(s => s.HallId == id, ct))
            return BadRequest(new { error = "Cannot delete a hall that still has showtimes." });

        _db.Halls.Remove(hall);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
