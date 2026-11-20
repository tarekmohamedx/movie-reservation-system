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

    public async Task EnsureSeedAdminAsync(CancellationToken ct = default)
    {
        if (await _db.Users.AnyAsync(u => u.Role == Role.Admin, ct))
        {
            return;
        }

        var admin = new User
        {
            Username = DevUsername,
            Email = DevEmail,
            PasswordHash = PasswordHasher.Hash(DevPassword),
            Role = Role.Admin
        };
        _db.Users.Add(admin);
        await _db.SaveChangesAsync(ct);

        _logger.LogWarning(
            "DEV SEED ADMIN CREATED: username='{Username}' password='{Password}' — change these credentials before production use (C13).",
            DevUsername, DevPassword);
    }
}