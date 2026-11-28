namespace MovieReservationSystem.Core.Entities;

public class ReservationSeat
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;
    public Guid SeatId { get; set; }
    public Seat Seat { get; set; } = null!;

    /// <summary>
    /// Denormalised from Reservation.ShowtimeId so a filtered unique index can span
    /// (SeatId, ShowtimeId). A physical seat may be booked again for a different
    /// showtime (C24), so uniqueness must be per showtime (A2).
    /// </summary>
    public Guid ShowtimeId { get; set; }
    public Showtime Showtime { get; set; } = null!;

    /// <summary>
    /// Null = active hold (Pending or Confirmed). Set when Cancelled / Expired /
    /// ShowtimeCancelled releases the seat (D6); this is the filter for the unique index.
    /// </summary>
    public DateTime? ReleasedAt { get; set; }

    public decimal PriceLocked { get; set; }
}
