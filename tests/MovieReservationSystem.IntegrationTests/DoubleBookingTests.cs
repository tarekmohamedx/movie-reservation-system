using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Core.Entities;
using Xunit;

namespace MovieReservationSystem.IntegrationTests;

[Collection("api")]
public class DoubleBookingTests(ApiFixture api)
{
    // 1) The database rule itself, with no API in the way.
    [Fact]
    public async Task Database_rejects_a_second_active_hold_on_the_same_seat()
    {
        var show = await api.SeedShowAsync(1);
        var user = await api.SeedUserAsync();

        await AddReservationAsync(show, user, show.SeatIds[0]);

        // Second active hold on the same seat + showtime must hit the unique index.
        await Assert.ThrowsAsync<DbUpdateException>(
            () => AddReservationAsync(show, user, show.SeatIds[0]));
    }

    // 2) The filter: a released seat can be booked again.
    [Fact]
    public async Task A_released_seat_can_be_booked_again()
    {
        var show = await api.SeedShowAsync(1);
        var user = await api.SeedUserAsync();
        var firstId = await AddReservationAsync(show, user, show.SeatIds[0]);

        await api.WithDbAsync(async db =>
        {
            await db.ReservationSeats.Where(rs => rs.ReservationId == firstId)
                .ExecuteUpdateAsync(s => s.SetProperty(rs => rs.ReleasedAt, DateTime.UtcNow));
            return 0;
        });

        await AddReservationAsync(show, user, show.SeatIds[0]); // must not throw
    }

    // 3) The real thing: many users hit the API at the same moment for the same seat.
    [Fact]
    public async Task Only_one_of_many_simultaneous_requests_gets_the_seat()
    {
        var show = await api.SeedShowAsync(1);
        var users = new List<User>();
        for (var i = 0; i < 10; i++) users.Add(await api.SeedUserAsync());

        var gate = new TaskCompletionSource();
        var tasks = users.Select(async u =>
        {
            var client = api.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", api.TokenFor(u));
            await gate.Task; // everyone waits here, then all fire together
            var res = await client.PostAsJsonAsync("/reservations",
                new { showtimeId = show.ShowtimeId, seatIds = new[] { show.SeatIds[0] } });
            return res.StatusCode;
        }).ToList();

        gate.SetResult();
        var codes = await Task.WhenAll(tasks);

        Assert.Single(codes, c => c == HttpStatusCode.Created);
        Assert.Equal(9, codes.Count(c => c == HttpStatusCode.Conflict));

        var active = await api.WithDbAsync(db => db.ReservationSeats
            .CountAsync(rs => rs.ShowtimeId == show.ShowtimeId && rs.ReleasedAt == null));
        Assert.Equal(1, active);
    }

    private Task<Guid> AddReservationAsync(TestShow show, User user, Guid seatId) =>
        api.WithDbAsync(async db =>
        {
            var reservation = new Reservation
            {
                UserId = user.Id,
                ShowtimeId = show.ShowtimeId,
                ExpiresAt = DateTime.UtcNow.AddMinutes(10)
            };
            reservation.Seats.Add(new ReservationSeat
            {
                SeatId = seatId, ShowtimeId = show.ShowtimeId, PriceLocked = 100m
            });
            db.Reservations.Add(reservation);
            await db.SaveChangesAsync();
            return reservation.Id;
        });
}
