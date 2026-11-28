using MovieReservationSystem.Core.Entities;

namespace MovieReservationSystem.Api.Contracts;

/// <summary>All selected seats are claimed in one transaction, or none are (A1, A4).</summary>
public record ReservationCreateRequest(Guid ShowtimeId, List<Guid> SeatIds);

public record ReservationSeatResponse(Guid SeatId, string SeatLabel, decimal PriceLocked, bool Released);

public record ReservationResponse(
    Guid Id,
    Guid ShowtimeId,
    DateTime StartTime,
    string MovieTitle,
    Guid CinemaId,
    string CinemaName,
    Guid HallId,
    string HallName,
    ReservationStatus Status,
    DateTime CreatedAt,
    DateTime? ExpiresAt,
    decimal TotalPrice,
    string Currency,
    List<ReservationSeatResponse> Seats);
