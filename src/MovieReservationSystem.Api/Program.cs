using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Infrastructure.External;
using MovieReservationSystem.Infrastructure.Persistence;
using MovieReservationSystem.Infrastructure.Seed;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddDbContext<MovieReservationDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.Configure<TmdbOptions>(builder.Configuration.GetSection("Tmdb"));
builder.Services.AddHttpClient<TmdbClient>();
builder.Services.AddScoped<SeedAdminService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Apply pending migrations and seed the initial admin (C13) on startup.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MovieReservationDbContext>();
    await db.Database.MigrateAsync();
    var seeder = scope.ServiceProvider.GetRequiredService<SeedAdminService>();
    await seeder.EnsureSeedAdminAsync();
}

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

app.MapGet("/tmdb/movies/{id:int}", async (int id, TmdbClient client, CancellationToken ct) =>
{
    var movie = await client.GetByIdAsync(id, ct);
    if (movie is null) return Results.NotFound();
    return Results.Ok(new
    {
        movie.Id,
        movie.Title,
        movie.Overview,
        PosterUrl = client.PosterUrl(movie.PosterPath),
        movie.Runtime,
        movie.ReleaseDate,
        movie.GenreIds
    });
});

app.Run();