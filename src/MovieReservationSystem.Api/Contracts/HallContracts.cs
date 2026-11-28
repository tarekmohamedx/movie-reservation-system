namespace MovieReservationSystem.Api.Contracts;

/// <summary>
/// Hall creation. Either give <see cref="RowSizes"/> (e.g. [8, 10, 8]) or the shorthand
/// <see cref="Rows"/> + <see cref="SeatsPerRow"/>. Seats are generated, never created by hand (C14).
/// </summary>
public record HallCreateRequest(string? Name, List<int>? RowSizes, int? Rows, int? SeatsPerRow);
