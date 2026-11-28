using MovieReservationSystem.Core.Entities;

namespace MovieReservationSystem.Api.Contracts;

/// <summary>C35/D2: per-showtime capacity (reserved vs available seats).</summary>
public record CapacityReportItem(
    Guid ShowtimeId,
    Guid MovieId,
    string MovieTitle,
    Guid CinemaId,
    string CinemaName,
    Guid HallId,
    string HallName,
    DateTime StartTime,
    decimal Price,
    string Currency,
    bool IsCancelled,
    int Capacity,
    int Reserved,
    int Available);

/// <summary>D11: revenue grouped by currency + per-showtime breakdown.</summary>
public record RevenueByCurrency(decimal Amount, string Currency);

public record RevenueShowtimeItem(
    Guid ShowtimeId,
    string MovieTitle,
    string CinemaName,
    string HallName,
    DateTime StartTime,
    string Currency,
    int ConfirmedSeats,
    decimal Revenue);

public record RevenueReport(
    List<RevenueByCurrency> Totals,
    List<RevenueShowtimeItem> Items);

/// <summary>C35/U13: a failed booking attempt as stored for reporting.</summary>
public record FailedBookingAttemptItem(
    Guid Id,
    Guid UserId,
    string Username,
    Guid ShowtimeId,
    string MovieTitle,
    string CinemaName,
    string HallName,
    DateTime StartTime,
    string Reason,
    string SeatLabels,
    DateTime AttemptedAt,
    Guid? ReservationId);