namespace MovieReservationSystem.Api.Contracts;

/// <summary>Availability window for a movie at one cinema (C17).</summary>
public record MovieAvailabilityRequest(Guid CinemaId, DateTime AvailableFrom, DateTime AvailableUntil);

/// <summary>
/// Movie creation. Supply <see cref="TmdbId"/> to pull from TMDB; any field given here
/// overrides the external value (C16). <see cref="Availability"/> is required (C17).
/// </summary>
public record MovieCreateRequest(
    int? TmdbId,
    string? Title,
    string? Description,
    string? PosterUrl,
    int? DurationMinutes,
    DateTime? ReleaseDate,
    List<string>? Genres,
    List<MovieAvailabilityRequest>? Availability);

/// <summary>
/// Movie update. Null means "leave unchanged"; a non-null list replaces the whole set.
/// </summary>
public record MovieUpdateRequest(
    string? Title,
    string? Description,
    string? PosterUrl,
    int? DurationMinutes,
    DateTime? ReleaseDate,
    List<string>? Genres,
    List<MovieAvailabilityRequest>? Availability);

public record MovieAvailabilityResponse(
    Guid CinemaId,
    string Cinema,
    DateTime AvailableFrom,
    DateTime AvailableUntil);

public record MovieResponse(
    Guid Id,
    string Title,
    string Description,
    string PosterUrl,
    int DurationMinutes,
    DateTime? ReleaseDate,
    List<string> Genres,
    List<MovieAvailabilityResponse> Availability,
    List<ShowtimeSummaryResponse>? Showtimes = null,
    List<ShowtimeShiftResponse>? ShiftedShowtimes = null);

/// <summary>Showtime included in the "movies for a date" response (C8).</summary>
public record ShowtimeSummaryResponse(
    Guid Id,
    DateTime StartTime,
    decimal Price,
    string Currency,
    Guid HallId,
    string HallName,
    Guid CinemaId,
    string CinemaName,
    bool IsCancelled);

/// <summary>C21: a showtime moved by an automatic duration-change reschedule.</summary>
public record ShowtimeShiftResponse(Guid ShowtimeId, DateTime OldStartTime, DateTime NewStartTime);

/// <summary>Candidate returned by the TMDB search endpoint (admin picks one to add).</summary>
public record TmdbCandidate(
    int TmdbId,
    string Title,
    DateTime? ReleaseDate,
    int? RuntimeMinutes,
    string PosterUrl,
    List<int> GenreIds,
    string? Overview = null);
