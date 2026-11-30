using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Infrastructure.Persistence;
using MovieReservationSystem.Infrastructure.Security;

namespace MovieReservationSystem.Infrastructure.Seed;

public class SeedAdminService
{
    private readonly MovieReservationDbContext _db;
    private readonly ILogger<SeedAdminService> _logger;

    public const string DevUsername = "admin";
    public const string DevEmail = "admin@example.com";
    public const string DevPassword = "admin";

    public SeedAdminService(MovieReservationDbContext db, ILogger<SeedAdminService> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>
    /// Creates the first admin when none exists. For a public deployment pass a username and
    /// password (from configuration/env vars) so the well-known dev credentials are never used.
    /// </summary>
    public async Task EnsureSeedAdminAsync(
        string? username = null, string? password = null, CancellationToken ct = default)
    {
        if (await _db.Users.AnyAsync(u => u.Role == Role.Admin, ct))
        {
            return;
        }

        var useDevCredentials = string.IsNullOrWhiteSpace(password);
        var adminUsername = string.IsNullOrWhiteSpace(username) ? DevUsername : username.Trim();
        var admin = new User
        {
            Username = adminUsername,
            Email = DevEmail,
            PasswordHash = PasswordHasher.Hash(useDevCredentials ? DevPassword : password!),
            Role = Role.Admin
        };
        _db.Users.Add(admin);
        await _db.SaveChangesAsync(ct);

        if (useDevCredentials)
        {
            _logger.LogWarning(
                "DEV SEED ADMIN CREATED: username='{Username}' password='{Password}' - change these credentials before production use (C13).",
                DevUsername, DevPassword);
        }
        else
        {
            _logger.LogInformation("Seed admin '{Username}' created from configuration.", adminUsername);
        }
    }
}
