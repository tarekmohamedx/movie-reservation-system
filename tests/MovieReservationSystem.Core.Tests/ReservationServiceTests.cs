using MovieReservationSystem.Core.Services;
using Xunit;

namespace MovieReservationSystem.Core.Tests;

public class ReservationServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void HoldExpiresAt_AddsTenMinutes()
    {
        var expires = ReservationService.HoldExpiresAt(Now);
        Assert.Equal(Now.AddMinutes(ReservationService.HoldMinutes), expires);
        Assert.Equal(10, ReservationService.HoldMinutes);
    }

    [Fact]
    public void IsBookable_True_WhenShowtimeInFuture()
    {
        Assert.True(ReservationService.IsBookable(Now.AddMinutes(1), Now));
    }

    [Fact]
    public void IsBookable_False_WhenShowtimeStartedOrPassed()
    {
        Assert.False(ReservationService.IsBookable(Now, Now));
        Assert.False(ReservationService.IsBookable(Now.AddMinutes(-1), Now));
    }

    [Fact]
    public void CanCancel_False_InsideThirtyMinuteGrace()
    {
        Assert.False(ReservationService.CanCancel(Now.AddMinutes(30), Now));
        Assert.False(ReservationService.CanCancel(Now.AddMinutes(10), Now));
    }

    [Fact]
    public void CanCancel_True_BeforeGraceWindow()
    {
        Assert.True(ReservationService.CanCancel(Now.AddMinutes(31), Now));
    }

    [Fact]
    public void ValidateSeatSelection_RejectsEmpty()
    {
        var (ok, error) = ReservationService.ValidateSeatSelection(Array.Empty<Guid>());
        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void ValidateSeatSelection_RejectsDuplicates()
    {
        var seat = Guid.NewGuid();
        var (ok, error) = ReservationService.ValidateSeatSelection(new[] { seat, seat });
        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void ValidateSeatSelection_AcceptsDistinctSeats()
    {
        var (ok, error) = ReservationService.ValidateSeatSelection(new[] { Guid.NewGuid(), Guid.NewGuid() });
        Assert.True(ok);
        Assert.Null(error);
    }
}
