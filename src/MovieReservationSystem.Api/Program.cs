using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using MovieReservationSystem.Api.Configuration;
using MovieReservationSystem.Api.Services;
using MovieReservationSystem.Api.Jobs;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure;
using MovieReservationSystem.Infrastructure.External;
using MovieReservationSystem.Infrastructure.Notifications;
using MovieReservationSystem.Infrastructure.Payments;
using MovieReservationSystem.Infrastructure.Persistence;
using MovieReservationSystem.Infrastructure.Seed;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi(options =>
{
    // Swagger UI "Authorize" button: lets you paste the JWT from POST /account/login.
    options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste the token from POST /account/login (no 'Bearer ' prefix)."
        };

        document.Security ??= new List<OpenApiSecurityRequirement>();
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
        });

        return Task.CompletedTask;
    });
});
// Sprint 14 (D25): browser origins come from Cors:AllowedOrigins (comma-separated)
// so the same image works for local dev, Docker and deployment.
var corsOptions = builder.Configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>()
    ?? new CorsOptions();
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(corsOptions.ParseOrigins())
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()));
builder.Services.AddDbContext<MovieReservationDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.Configure<TmdbOptions>(builder.Configuration.GetSection("Tmdb"));
builder.Services.AddHttpClient<TmdbClient>();
builder.Services.AddScoped<SeedAdminService>();
builder.Services.AddScoped<NotificationOutboxService>();
builder.Services.Configure<PaymentGatewayOptions>(builder.Configuration.GetSection("PaymentGateway"));
builder.Services.Configure<StripeOptions>(builder.Configuration.GetSection("Stripe"));
builder.Services.AddHttpClient<StripeClient>((sp, http) => { })
    .AddTypedClient((http, sp) =>
        new StripeClient(http, sp.GetRequiredService<IOptions<StripeOptions>>().Value.SecretKey));
builder.Services.AddScoped<IPaymentGateway>(sp =>
{
    var gw = sp.GetRequiredService<IOptions<PaymentGatewayOptions>>().Value;
    return string.Equals(gw.Provider, "Stripe", StringComparison.OrdinalIgnoreCase)
        ? new StripePaymentGateway(sp.GetRequiredService<StripeClient>())
        : new SandboxPaymentGateway(gw.ForceDeclinePrefix);
});
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<EmailSender>();
builder.Services.AddHostedService<PendingExpiryWorker>();
builder.Services.AddHostedService<RefundWorker>();
builder.Services.AddHostedService<NotificationDeliveryWorker>();

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AuthService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key))
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("booking", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();

// Public deployments must not run with the repo's dev secrets (set Jwt__Key and
// PaymentGateway__WebhookSecret as environment variables on the host).
if (app.Environment.IsProduction())
{
    const string devJwtKey = "DEV_ONLY_CHANGE_ME_32_CHAR_MINIMUM_SECRET_KEY";
    const string devWebhookSecret = "DEV_ONLY_CHANGE_ME_gateway_webhook_secret";
    if (jwt.Key == devJwtKey)
        throw new InvalidOperationException("Jwt:Key is still the development value. Set the Jwt__Key environment variable.");
    var gatewaySecret = builder.Configuration["PaymentGateway:WebhookSecret"];
    if (gatewaySecret == devWebhookSecret)
        throw new InvalidOperationException("PaymentGateway:WebhookSecret is still the development value. Set PaymentGateway__WebhookSecret.");
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Movie Reservation System API v1");
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "Movie Reservation System API";
    });
}

app.UseHttpsRedirection();
app.UseRouting();
// CORS must run before authentication/authorization so that 401/403 responses also carry the
// CORS headers; otherwise the browser reports a network error and the SPA cannot react to it.
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Apply pending migrations and seed the initial admin (C13) on startup.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MovieReservationDbContext>();
    await db.Database.MigrateAsync();
    var seeder = scope.ServiceProvider.GetRequiredService<SeedAdminService>();
    await seeder.EnsureSeedAdminAsync(
        builder.Configuration["Seed:AdminUsername"],
        builder.Configuration["Seed:AdminPassword"]);
}

app.MapControllers();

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
}).RequireRateLimiting("auth");

app.Run();
public partial class Program { }
