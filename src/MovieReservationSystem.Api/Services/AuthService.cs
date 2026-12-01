using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Infrastructure.Persistence;
using MovieReservationSystem.Infrastructure.Security;

namespace MovieReservationSystem.Api.Services;

public class AuthService
{
    private readonly MovieReservationDbContext _db;
    private readonly TokenService _tokens;

    public AuthService(MovieReservationDbContext db, TokenService tokens)
    {
        _db = db;
        _tokens = tokens;
    }

    public async Task<(bool Ok, string? Error, User? User)> RegisterAsync(
        string username, string email, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Trim().Length < 3)
            return (false, "Username must be at least 3 characters.", null);
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return (false, "A valid email is required.", null);
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12 || password.Length > 128)
            return (false, "Password must be 12 to 128 characters.", null);

        username = username.Trim();
        email = email.Trim().ToLowerInvariant();

        if (await _db.Users.AnyAsync(u => u.Username == username, ct))
            return (false, "Username is already taken.", null);
        if (await _db.Users.AnyAsync(u => u.Email == email, ct))
            return (false, "Email is already registered.", null);

        var user = new User
        {
            Username = username,
            Email = email,
            PasswordHash = PasswordHasher.Hash(password),
            Role = Role.User
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);
        return (true, null, user);
    }

    public async Task<(bool Ok, string? Error, string? Token, User? User)> LoginAsync(
        string usernameOrEmail, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(usernameOrEmail) || string.IsNullOrWhiteSpace(password))
            return (false, "Invalid credentials.", null, null);

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Username == usernameOrEmail || u.Email == usernameOrEmail.ToLowerInvariant(), ct);
        if (user is null || !PasswordHasher.Verify(password, user.PasswordHash))
            return (false, "Invalid credentials.", null, null);

        if (PasswordHasher.NeedsRehash(user.PasswordHash))
        {
            user.PasswordHash = PasswordHasher.Hash(password);
            await _db.SaveChangesAsync(ct);
        }
        return (true, null, _tokens.CreateToken(user), user);
    }
}