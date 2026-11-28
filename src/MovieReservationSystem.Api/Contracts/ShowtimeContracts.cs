namespace MovieReservationSystem.Api.Contracts;

public record ShowtimeCreateRequest(
    Guid MovieId,
    Guid HallId,
    DateTime StartTime,
    decimal Price,
    string? Currency);

public record ShowtimeResponse(
    Guid Id,
    Guid MovieId,
    string MovieTitle,
    Guid HallId,
    string HallName,
    Guid CinemaId,
    string CinemaName,
    DateTime StartTime,
    decimal Price,
    string Currency,
    DateTime CreatedAt);
