using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[Route("users")]
[Authorize]
public class UserController : ControllerBase
{
    private readonly MovieReservationDbContext _db;

    public UserController(MovieReservationDbContext db) => _db = db;

    [HttpPost("{id:guid}/promote")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Promote(Guid id, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound(new { error = "User not found." });
        if (user.Role == Role.Admin) return Ok(new { message = "User is already an admin." });

        user.Role = Role.Admin;
        await _db.SaveChangesAsync(ct);
        return Ok(new { message = "User promoted to admin.", user.Id, Role = user.Role.ToString() });
    }
}