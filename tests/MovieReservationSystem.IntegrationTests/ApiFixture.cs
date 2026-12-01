using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using MovieReservationSystem.Api.Services;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Infrastructure.Persistence;
using Testcontainers.MsSql;
using Xunit;

namespace MovieReservationSystem.IntegrationTests;

/// <summary>
/// Starts a REAL SQL Server in Docker once, then boots the whole API against it.
/// Program.cs runs the EF migrations on startup, so the database has the real
/// schema, including the filtered unique index.
/// </summary>
public class ApiFixture : IAsyncLifetime
{
    public const string WebhookSecret = "DEV_ONLY_CHANGE_ME_gateway_webhook_secret"; // from appsettings.json

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private WebApplicationFactory<Program> _factory = null!;

    public HttpClient CreateClient() => _factory.CreateClient();
    public IServiceProvider Services => _factory.Services;

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        // Env vars are read when the app builds its configuration, so set them first.
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection", _sql.GetConnectionString());
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        _ = _factory.Services; // boot now: applies migrations
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _sql.DisposeAsync();
    }

    /// <summary>Run code with a fresh DbContext (new scope).</summary>
    public async Task<T> WithDbAsync<T>(Func<MovieReservationDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<MovieReservationDbContext>());
    }

    public string TokenFor(User user)
    {
        using var scope = Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<TokenService>().CreateToken(user);
    }

    /// <summary>One showtime with a hall of <paramref name="seatCount"/> seats, ready to book.</summary>
    public async Task<TestShow> SeedShowAsync(int seatCount = 3)
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        return await WithDbAsync(async db =>
        {
            var cinema = new Cinema { Name = "C" + id, Address = "x" };
            var hall = new Hall { Cinema = cinema, Name = "H" + id, RowSizes = seatCount.ToString() };
            var seats = Enumerable.Range(1, seatCount)
                .Select(n => new Seat { Hall = hall, Row = "A", Number = n, Label = "A" + n }).ToList();
            var movie = new Movie { Title = "M" + id, Description = "d", PosterUrl = "p", DurationMinutes = 100 };
            var showtime = new Showtime
            {
                Movie = movie, Hall = hall, StartTime = DateTime.UtcNow.AddDays(2), Price = 100m
            };
            db.AddRange(cinema, hall, movie, showtime);
            db.Seats.AddRange(seats);
            await db.SaveChangesAsync();
            return new TestShow(showtime.Id, seats.Select(s => s.Id).ToList());
        });
    }

    public async Task<User> SeedUserAsync()
    {
        var id = Guid.NewGuid().ToString("N")[..10];
        return await WithDbAsync(async db =>
        {
            var user = new User { Username = "u" + id, Email = id + "@test.local", PasswordHash = "x" };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        });
    }
}

public record TestShow(Guid ShowtimeId, List<Guid> SeatIds);

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFixture> { }
