namespace MovieReservationSystem.Core.Services;

/// <summary>
/// Reservation timing and selection rules (C25, C31, D7, U1, U11).
/// </summary>
public static class ReservationService
{
    /// <summary>Pending hold duration at checkout (C25).</summary>
    public const int HoldMinutes = 10;

    /// <summary>User cancellation grace period, approved via U7 (D7).</summary>
    public static readonly TimeSpan CancellationGrace = TimeSpan.FromMinutes(30);

    public static DateTime HoldExpiresAt(DateTime nowUtc) => nowUtc.AddMinutes(HoldMinutes);

    /// <summary>U1: booking is allowed while the showtime is strictly in the future.</summary>
    public static bool IsBookable(DateTime startTimeUtc, DateTime nowUtc) => startTimeUtc > nowUtc;

    /// <summary>D7: cancellation allowed only while start is more than 30 min away.</summary>
    public static bool CanCancel(DateTime startTimeUtc, DateTime nowUtc) =>
        startTimeUtc - nowUtc > CancellationGrace;

    /// <summary>U11: any non-empty subset of available seats; no min/max beyond that.</summary>
    public static (bool Ok, string? Error) ValidateSeatSelection(IReadOnlyList<Guid> seatIds)
    {
        if (seatIds.Count == 0)
            return (false, "Select at least one seat.");

        if (seatIds.Distinct().Count() != seatIds.Count)
            return (false, "A seat can be selected only once.");

        return (true, null);
    }
}
