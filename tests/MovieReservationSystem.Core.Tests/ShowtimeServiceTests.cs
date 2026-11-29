using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using Xunit;

namespace MovieReservationSystem.Core.Tests;

public class ShowtimeServiceTests
{
    private static Movie Movie(int duration = 120, bool deleted = false) =>
        new() { Title = "Test Movie", DurationMinutes = duration, IsDeleted = deleted };

    private static Showtime ShowAt(DateTime start, Movie movie) =>
        new() { StartTime = start, Movie = movie, MovieId = movie.Id, HallId = Guid.NewGuid() };

    private static readonly DateTime T0 = new(2026, 12, 5, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void BlockEnd_IsDurationPlusTwentyFiveMinuteBreak()
    {
        var show = ShowAt(T0, Movie(duration: 120));
        Assert.Equal(T0.AddMinutes(145), ShowtimeService.BlockEnd(show));
    }

    [Fact]
    public void BlocksOverlap_True_WhenNextStartsInsideOccupiedBlock()
    {
        var movie = Movie(duration: 120);
        var a = ShowAt(T0, movie);
        var b = ShowAt(T0.AddMinutes(120), movie); // starts at credits, inside the 25-min break
        Assert.True(ShowtimeService.BlocksOverlap(a, b));
    }

    [Fact]
    public void BlocksOverlap_False_WhenNextStartsAtBlockEnd()
    {
        var movie = Movie(duration: 120);
        var a = ShowAt(T0, movie);
        var b = ShowAt(T0.AddMinutes(145), movie); // exactly after duration + breaks
        Assert.False(ShowtimeService.BlocksOverlap(a, b));
    }

    [Fact]
    public void BlocksOverlap_False_ForBackToBackDifferentDays()
    {
        var movie = Movie(duration: 120);
        var a = ShowAt(T0, movie);
        var b = ShowAt(T0.AddDays(1), movie);
        Assert.False(ShowtimeService.BlocksOverlap(a, b));
    }

    private static MovieAvailability Window(DateTime from, DateTime until) =>
        new() { AvailableFrom = from, AvailableUntil = until };

    [Fact]
    public void ValidateNewShowtime_RejectsDeletedMovie()
    {
        var (ok, error) = ShowtimeService.ValidateNewShowtime(
            Movie(deleted: true), new Hall(), Window(T0.AddDays(-1), T0.AddDays(1)),
            T0, 100m, "EGP", Array.Empty<Showtime>());
        Assert.False(ok);
        Assert.Equal("Movie not found.", error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public void ValidateNewShowtime_RejectsNonPositivePrice(decimal price)
    {
        var (ok, _) = ShowtimeService.ValidateNewShowtime(
            Movie(), new Hall(), Window(T0.AddDays(-1), T0.AddDays(1)),
            T0, price, "EGP", Array.Empty<Showtime>());
        Assert.False(ok);
    }

    [Theory]
    [InlineData("")]
    [InlineData("EG")]
    [InlineData("EGPP")]
    public void ValidateNewShowtime_RejectsBadCurrency(string currency)
    {
        var (ok, _) = ShowtimeService.ValidateNewShowtime(
            Movie(), new Hall(), Window(T0.AddDays(-1), T0.AddDays(1)),
            T0, 100m, currency, Array.Empty<Showtime>());
        Assert.False(ok);
    }

    [Fact]
    public void ValidateNewShowtime_RejectsWhenNoAvailabilityWindow()
    {
        var (ok, _) = ShowtimeService.ValidateNewShowtime(
            Movie(), new Hall(), null, T0, 100m, "EGP", Array.Empty<Showtime>());
        Assert.False(ok);
    }

    [Fact]
    public void ValidateNewShowtime_RejectsStartOutsideWindow()
    {
        var (ok, _) = ShowtimeService.ValidateNewShowtime(
            Movie(), new Hall(), Window(T0.AddHours(1), T0.AddDays(1)),
            T0, 100m, "EGP", Array.Empty<Showtime>());
        Assert.False(ok);
    }

    [Fact]
    public void ValidateNewShowtime_RejectsConflictInSameHall()
    {
        var movie = Movie(duration: 120);
        var existing = ShowAt(T0, movie);
        var (ok, error) = ShowtimeService.ValidateNewShowtime(
            movie, new Hall(), Window(T0.AddDays(-1), T0.AddDays(1)),
            T0.AddHours(2), 100m, "EGP", new[] { existing });
        Assert.False(ok);
        Assert.Contains("conflicts", error);
    }

    [Fact]
    public void ValidateNewShowtime_AcceptsValidSlot()
    {
        var movie = Movie(duration: 120);
        var existing = ShowAt(T0, movie);
        var (ok, error) = ShowtimeService.ValidateNewShowtime(
            movie, new Hall(), Window(T0.AddDays(-1), T0.AddDays(2)),
            T0.AddMinutes(145), 100m, "EGP", new[] { existing });
        Assert.True(ok);
        Assert.Null(error);
    }
}
