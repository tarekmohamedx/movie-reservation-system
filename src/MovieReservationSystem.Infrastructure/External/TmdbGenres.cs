namespace MovieReservationSystem.Infrastructure.External;

/// <summary>
/// TMDB genre ids mapped to local genre names. Used when an admin adds a movie by TMDB id
/// and does not supply their own genres (C16: admin edits override external data).
/// </summary>
public static class TmdbGenres
{
    private static readonly Dictionary<int, string> Map = new()
    {
        [28] = "Action",
        [12] = "Adventure",
        [16] = "Animation",
        [35] = "Comedy",
        [80] = "Crime",
        [99] = "Documentary",
        [18] = "Drama",
        [10751] = "Family",
        [14] = "Fantasy",
        [36] = "History",
        [27] = "Horror",
        [10402] = "Music",
        [9648] = "Mystery",
        [10749] = "Romance",
        [878] = "Science Fiction",
        [10770] = "TV Movie",
        [53] = "Thriller",
        [10752] = "War",
        [37] = "Western"
    };

    /// <summary>Maps TMDB genre ids to names, dropping unknown ids and duplicates.</summary>
    public static List<string> ToNames(IEnumerable<int> ids) =>
        ids.Where(Map.ContainsKey)
           .Select(id => Map[id])
           .Distinct(StringComparer.OrdinalIgnoreCase)
           .ToList();
}
