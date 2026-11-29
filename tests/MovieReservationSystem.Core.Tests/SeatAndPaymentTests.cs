using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using Xunit;

namespace MovieReservationSystem.Core.Tests;

public class SeatAvailabilityServiceTests
{
    private static Seat Seat(string row, int number) =>
        new() { Row = row, Number = number, Label = $"{row}{number}" };

    [Fact]
    public void Build_OrdersByRowThenNumber()
    {
        var seats = new[] { Seat("B", 1), Seat("A", 10), Seat("A", 2) };
        var result = SeatAvailabilityService.Build(seats, new HashSet<Guid>());
        Assert.Equal(new[] { "A2", "A10", "B1" }, result.Select(s => s.Label).ToArray());
    }

    [Fact]
    public void Build_MarksTakenSeatsUnavailable()
    {
        var taken = Seat("A", 1);
        var free = Seat("A", 2);
        var result = SeatAvailabilityService.Build(
            new[] { taken, free }, new HashSet<Guid> { taken.Id });

        Assert.False(result.Single(s => s.SeatId == taken.Id).IsAvailable);
        Assert.True(result.Single(s => s.SeatId == free.Id).IsAvailable);
    }
}

public class PaymentServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ValidateReceipt_RequiresReceiptNumber()
    {
        Assert.False(PaymentService.ValidateReceipt(null, 100m).Ok);
        Assert.False(PaymentService.ValidateReceipt("  ", 100m).Ok);
    }

    [Fact]
    public void ValidateReceipt_RejectsOverlongReceiptNumber()
    {
        Assert.False(PaymentService.ValidateReceipt(new string('x', 101), 100m).Ok);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void ValidateReceipt_RejectsNonPositiveAmount(decimal amount)
    {
        Assert.False(PaymentService.ValidateReceipt("RCPT-1", amount).Ok);
    }

    [Fact]
    public void ValidateReceipt_AcceptsValidInput()
    {
        var (ok, error) = PaymentService.ValidateReceipt("RCPT-1", 250.5m);
        Assert.True(ok);
        Assert.Null(error);
    }

    [Fact]
    public void ValidateFailure_RequiresReason()
    {
        Assert.False(PaymentService.ValidateFailure(null).Ok);
        Assert.False(PaymentService.ValidateFailure("").Ok);
    }

    [Fact]
    public void ValidateFailure_AcceptsReason()
    {
        Assert.True(PaymentService.ValidateFailure("Card declined").Ok);
    }

    [Fact]
    public void HoldStillValid_True_BeforeExpiry()
    {
        Assert.True(PaymentService.HoldStillValid(Now.AddMinutes(1), Now));
    }

    [Fact]
    public void HoldStillValid_False_AtOrAfterExpiry_OrWhenNull()
    {
        Assert.False(PaymentService.HoldStillValid(Now, Now));
        Assert.False(PaymentService.HoldStillValid(Now.AddMinutes(-1), Now));
        Assert.False(PaymentService.HoldStillValid(null, Now));
    }
}
