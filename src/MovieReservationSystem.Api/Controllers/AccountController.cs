using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Api.Services;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[EnableRateLimiting("auth")]
[Route("account")]
public class AccountController : ControllerBase
{
    private readonly AuthService _auth;

    public AccountController(AuthService auth) => _auth = auth;

    [HttpPost("signup")]
    public async Task<IActionResult> Signup([FromBody] SignupRequest request, CancellationToken ct)
    {
        var (ok, error, user) = await _auth.RegisterAsync(request.Username, request.Email, request.Password, ct);
        if (!ok) return BadRequest(new { error });
        return Ok(new { user!.Id, user.Username, user.Email, Role = user.Role.ToString() });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var (ok, error, token, user) = await _auth.LoginAsync(request.UsernameOrEmail, request.Password, ct);
        if (!ok) return Unauthorized(new { error });
        return Ok(new
        {
            token,
            user = new { user!.Id, user.Username, user.Email, Role = user.Role.ToString() }
        });
    }
}