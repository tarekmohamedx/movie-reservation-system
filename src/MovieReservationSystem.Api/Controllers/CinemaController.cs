using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[Route("cinemas")]
public class CinemaController : ControllerBase
{
    private readonly MovieReservationDbContext _db;

    public CinemaController(MovieReservationDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var cinemas = await _db.Cinemas
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Address,
                HallCount = c.Halls.Count
            })
            .ToListAsync(ct);
        return Ok(cinemas);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var cinema = await _db.Cinemas
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Address,
                Halls = c.Halls
                    .OrderBy(h => h.Name)
                    .Select(h => new { h.Id, h.Name, h.RowSizes, SeatCount = h.Seats.Count })
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        return cinema is null
            ? NotFound(new { error = "Cinema not found." })
            : Ok(cinema);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] CinemaRequest request, CancellationToken ct)
    {
        var (ok, error, cinema) = await BuildAsync(request, null, ct);
        if (!ok) return error == DuplicateName ? Conflict(new { error }) : BadRequest(new { error });

        _db.Cinemas.Add(cinema!);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = cinema!.Id },
            new { cinema.Id, cinema.Name, cinema.Address });
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] CinemaRequest request, CancellationToken ct)
    {
        var cinema = await _db.Cinemas.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (cinema is null) return NotFound(new { error = "Cinema not found." });

        var (ok, error, updated) = await BuildAsync(request, id, ct);
        if (!ok) return error == DuplicateName ? Conflict(new { error }) : BadRequest(new { error });

        cinema.Name = updated!.Name;
        cinema.Address = updated.Address;
        await _db.SaveChangesAsync(ct);

        return Ok(new { cinema.Id, cinema.Name, cinema.Address });
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var cinema = await _db.Cinemas.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (cinema is null) return NotFound(new { error = "Cinema not found." });

        if (await _db.Halls.AnyAsync(h => h.CinemaId == id, ct))
            return BadRequest(new { error = "Cannot delete a cinema that still has halls. Delete the halls first." });

        if (await _db.MovieAvailabilities.AnyAsync(a => a.CinemaId == id, ct))
            return BadRequest(new { error = "Cannot delete a cinema that is still used by movie availability windows." });

        _db.Cinemas.Remove(cinema);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private const string DuplicateName = "A cinema with this name already exists.";

    /// <summary>Validates and normalises a cinema payload. <paramref name="existingId"/> excludes self on update.</summary>
    private async Task<(bool Ok, string? Error, Cinema? Cinema)> BuildAsync(
        CinemaRequest request, Guid? existingId, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return (false, "Name is required.", null);
        if (name.Length > 100)
            return (false, "Name cannot exceed 100 characters.", null);

        var address = request.Address?.Trim() ?? string.Empty;
        if (address.Length > 200)
            return (false, "Address cannot exceed 200 characters.", null);

        var duplicate = await _db.Cinemas.AnyAsync(
            c => c.Name == name && (existingId == null || c.Id != existingId), ct);
        if (duplicate)
            return (false, DuplicateName, null);

        return (true, null, new Cinema { Name = name, Address = address });
    }
}
