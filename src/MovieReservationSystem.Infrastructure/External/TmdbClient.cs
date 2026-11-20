using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace MovieReservationSystem.Infrastructure.External;

public class TmdbOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.themoviedb.org/3";
    public string ImageBaseUrl { get; set; } = "https://image.tmdb.org/t/p/w500";
}

public record TmdbMovieDto(
    int Id,
    string Title,
    string? Overview,
    string? PosterPath,
    int? Runtime,
    string? ReleaseDate,
    List<int> GenreIds);

public class TmdbClient
{
    private readonly HttpClient _http;
    private readonly TmdbOptions _options;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public TmdbClient(HttpClient http, IOptions<TmdbOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<TmdbMovieDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey)) return null;
        var url = $"{_options.BaseUrl}/movie/{id}?api_key={_options.ApiKey}";
        using var resp = await _http.GetAsync(url, ct);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var genreIds = new List<int>();
        if (root.TryGetProperty("genres", out var genres) && genres.ValueKind == JsonValueKind.Array)
        {
            foreach (var g in genres.EnumerateArray())
                if (g.TryGetProperty("id", out var gid)) genreIds.Add(gid.GetInt32());
        }
        else if (root.TryGetProperty("genre_ids", out var gids) && gids.ValueKind == JsonValueKind.Array)
        {
            foreach (var g in gids.EnumerateArray()) genreIds.Add(g.GetInt32());
        }
        return new TmdbMovieDto(
            root.GetProperty("id").GetInt32(),
            root.TryGetProperty("title", out var t) ? t.GetString() ?? string.Empty : string.Empty,
            root.TryGetProperty("overview", out var o) ? o.GetString() : null,
            root.TryGetProperty("poster_path", out var p) ? p.GetString() : null,
            root.TryGetProperty("runtime", out var r) && r.ValueKind != JsonValueKind.Null ? r.GetInt32() : null,
            root.TryGetProperty("release_date", out var rd) ? rd.GetString() : null,
            genreIds);
    }

    public async Task<List<TmdbMovieDto>> SearchAsync(string query, CancellationToken ct = default)
    {
        var result = new List<TmdbMovieDto>();
        if (string.IsNullOrWhiteSpace(_options.ApiKey) || string.IsNullOrWhiteSpace(query)) return result;
        var url = $"{_options.BaseUrl}/search/movie?api_key={_options.ApiKey}&query={Uri.EscapeDataString(query)}";
        using var resp = await _http.GetAsync(url, ct);
        if (!resp.IsSuccessStatusCode) return result;
        var json = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var results)) return result;
        foreach (var r in results.EnumerateArray())
        {
            var genreIds = new List<int>();
            if (r.TryGetProperty("genre_ids", out var gids) && gids.ValueKind == JsonValueKind.Array)
                foreach (var g in gids.EnumerateArray()) genreIds.Add(g.GetInt32());
            result.Add(new TmdbMovieDto(
                r.GetProperty("id").GetInt32(),
                r.TryGetProperty("title", out var t) ? t.GetString() ?? string.Empty : string.Empty,
                r.TryGetProperty("overview", out var o) ? o.GetString() : null,
                r.TryGetProperty("poster_path", out var p) ? p.GetString() : null,
                r.TryGetProperty("runtime", out var rt) && rt.ValueKind != JsonValueKind.Null ? rt.GetInt32() : null,
                r.TryGetProperty("release_date", out var rd) ? rd.GetString() : null,
                genreIds));
        }
        return result;
    }

    public string PosterUrl(string? posterPath) =>
        string.IsNullOrWhiteSpace(posterPath) ? string.Empty : $"{_options.ImageBaseUrl}{posterPath}";
}