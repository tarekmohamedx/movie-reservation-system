using MovieReservationSystem.Core.Entities;

namespace MovieReservationSystem.Core.Services;

/// <summary>
/// Seat generation for a hall (C14). The admin never creates seats one by one: they give
/// the per-row seat counts and the seats are generated. Row sizes may differ
/// (e.g. "8,10,8").
/// </summary>
public static class HallService
{
    public const int MaxRows = 26;          // rows are labelled A..Z
    public const int MaxSeatsPerRow = 100;
    public const int MaxSeatsPerHall = 1000;

    /// <summary>
    /// Generates the seats for a hall.
    /// Accepts either explicit <paramref name="rowSizes"/> (e.g. [8, 10, 8]) or the
    /// shorthand <paramref name="rows"/> + <paramref name="seatsPerRow"/>.
    /// </summary>
    public static (bool Ok, string? Error, string RowSizes, List<Seat> Seats) GenerateSeats(
        IReadOnlyList<int>? rowSizes,
        int? rows = null,
        int? seatsPerRow = null)
    {
        var sizes = ResolveRowSizes(rowSizes, rows, seatsPerRow);
        if (sizes.Error is not null) return (false, sizes.Error, string.Empty, new List<Seat>());

        var seatCount = 0;
        var seats = new List<Seat>();
        for (var rowIndex = 0; rowIndex < sizes.Sizes.Count; rowIndex++)
        {
            var rowLabel = ((char)('A' + rowIndex)).ToString();
            for (var number = 1; number <= sizes.Sizes[rowIndex]; number++)
            {
                seats.Add(new Seat { Row = rowLabel, Number = number, Label = $"{rowLabel}{number}" });
            }
            seatCount += sizes.Sizes[rowIndex];
        }

        if (seatCount > MaxSeatsPerHall)
            return (false, $"A hall cannot have more than {MaxSeatsPerHall} seats.", string.Empty, new List<Seat>());

        return (true, null, string.Join(",", sizes.Sizes), seats);
    }

    /// <summary>Validates the row-size inputs and normalises them to one list.</summary>
    public static (List<int> Sizes, string? Error) ResolveRowSizes(
        IReadOnlyList<int>? rowSizes, int? rows, int? seatsPerRow)
    {
        List<int> sizes;

        if (rowSizes is { Count: > 0 })
        {
            sizes = rowSizes.ToList();
        }
        else if (rows is not null && seatsPerRow is not null)
        {
            if (rows < 1) return (new List<int>(), "rows must be at least 1.");
            if (seatsPerRow < 1) return (new List<int>(), "seatsPerRow must be at least 1.");
            sizes = Enumerable.Repeat(seatsPerRow.Value, rows.Value).ToList();
        }
        else
        {
            return (new List<int>(), "Provide rowSizes (e.g. [8, 10, 8]) or rows + seatsPerRow.");
        }

        if (sizes.Count > MaxRows)
            return (new List<int>(), $"A hall cannot have more than {MaxRows} rows.");

        for (var i = 0; i < sizes.Count; i++)
        {
            if (sizes[i] < 1)
                return (new List<int>(), $"Row {((char)('A' + i))} must have at least 1 seat.");
            if (sizes[i] > MaxSeatsPerRow)
                return (new List<int>(), $"Row {((char)('A' + i))} cannot have more than {MaxSeatsPerRow} seats.");
        }

        return (sizes, null);
    }
}
