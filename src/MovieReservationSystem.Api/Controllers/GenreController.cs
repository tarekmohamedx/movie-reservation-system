using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[Route("genres")]
public class GenreController : ControllerBase
{
    private readonly MovieReservationDbContext _db;

    public GenreController(MovieReservationDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var genres = await _db.Genres
            .OrderBy(g => g.Name)
            .Select(g => new { g.Id, g.Name, MovieCount = g.MovieGenres.Count })
            .ToListAsync(ct);
        return Ok(genres);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] GenreRequest request, CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return BadRequest(new { error = "Name is required." });
        if (name.Length > 50)
            return BadRequest(new { error = "Name cannot exceed 50 characters." });

        if (await _db.Genres.AnyAsync(g => g.Name == name, ct))
            return Conflict(new { error = "This genre already exists." });

        var genre = new Genre { Name = name };
        _db.Genres.Add(genre);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(List), new { id = genre.Id }, new { genre.Id, genre.Name });
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var genre = await _db.Genres.FirstOrDefaultAsync(g => g.Id == id, ct);
        if (genre is null) return NotFound(new { error = "Genre not found." });

        if (await _db.MovieGenres.AnyAsync(mg => mg.GenreId == id, ct))
            return BadRequest(new { error = "Cannot delete a genre that is still assigned to movies." });

        _db.Genres.Remove(genre);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
