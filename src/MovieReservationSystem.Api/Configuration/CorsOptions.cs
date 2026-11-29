namespace MovieReservationSystem.Api.Configuration;

/// <summary>
/// Sprint 14 (D25): browser origins allowed to call the API. Supplied as a
/// comma-separated string via <c>Cors:AllowedOrigins</c> (env:
/// <c>Cors__AllowedOrigins</c>) so one image serves dev, Docker and deployment.
/// </summary>
public class CorsOptions
{
    public const string SectionName = "Cors";

    public string AllowedOrigins { get; set; } = string.Empty;

    private static readonly string[] DefaultOrigins =
    {
        "http://localhost:5173",
        "http://127.0.0.1:5173",
        "http://localhost:4173",
        "http://localhost:8080"
    };

    /// <summary>Configured origins, or the local development defaults when unset.</summary>
    public string[] ParseOrigins()
    {
        if (string.IsNullOrWhiteSpace(AllowedOrigins))
            return DefaultOrigins;

        var parsed = AllowedOrigins
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return parsed.Length > 0 ? parsed : DefaultOrigins;
    }
}
