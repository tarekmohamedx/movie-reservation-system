using MovieReservationSystem.Core.Entities;

namespace MovieReservationSystem.Core.Services;

public record SeatAvailability(Guid SeatId, string Row, int Number, string Label, bool IsAvailable);

/// <summary>Seat-level availability for one showtime (C9, C12, D9).</summary>
public static class SeatAvailabilityService
{
    public static List<SeatAvailability> Build(IEnumerable<Seat> seats, ISet<Guid> takenSeatIds) =>
        seats
            .OrderBy(s => s.Row)
            .ThenBy(s => s.Number)
            .Select(s => new SeatAvailability(s.Id, s.Row, s.Number, s.Label, !takenSeatIds.Contains(s.Id)))
            .ToList();
}
