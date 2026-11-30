using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MovieReservationSystem.Core.Entities;
using Xunit;

namespace MovieReservationSystem.IntegrationTests;

[Collection("api")]
public class PaymentWebhookTests(ApiFixture api)
{
    [Fact]
    public async Task Webhook_without_the_right_secret_is_rejected()
    {
        var (_, gatewayId) = await SeedPendingPaymentAsync();

        var res = await PostWebhookAsync("succeeded", gatewayId, secret: "wrong");

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Succeeded_confirms_the_reservation_and_a_replay_changes_nothing()
    {
        var (reservationId, gatewayId) = await SeedPendingPaymentAsync();

        var first = await PostWebhookAsync("succeeded", gatewayId);
        Assert.Equal("confirmed", await StatusOf(first));
        Assert.Equal(ReservationStatus.Confirmed, await ReservationStatusAsync(reservationId));

        // Gateways retry. The same event again must be a harmless no-op.
        var replay = await PostWebhookAsync("succeeded", gatewayId);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal("noop", await StatusOf(replay));
        Assert.Equal(ReservationStatus.Confirmed, await ReservationStatusAsync(reservationId));
    }

    [Fact]
    public async Task Failed_expires_the_reservation_and_releases_its_seats()
    {
        var (reservationId, gatewayId) = await SeedPendingPaymentAsync();

        var res = await PostWebhookAsync("failed", gatewayId, failureReason: "card declined");

        Assert.Equal("expired", await StatusOf(res));
        Assert.Equal(ReservationStatus.Expired, await ReservationStatusAsync(reservationId));
        var stillHeld = await api.WithDbAsync(db => db.ReservationSeats
            .CountAsync(rs => rs.ReservationId == reservationId && rs.ReleasedAt == null));
        Assert.Equal(0, stillHeld);
    }

    [Fact]
    public async Task A_late_succeeded_event_cannot_revive_an_expired_reservation()
    {
        var (reservationId, gatewayId) = await SeedPendingPaymentAsync();
        await PostWebhookAsync("failed", gatewayId);

        var late = await PostWebhookAsync("succeeded", gatewayId);

        Assert.Equal("noop", await StatusOf(late));
        Assert.Equal(ReservationStatus.Expired, await ReservationStatusAsync(reservationId));
    }

    [Fact]
    public async Task Unknown_payment_id_is_ignored_without_error()
    {
        var res = await PostWebhookAsync("succeeded", "does-not-exist");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("noop", await StatusOf(res));
    }

    private async Task<(Guid ReservationId, string GatewayId)> SeedPendingPaymentAsync()
    {
        var show = await api.SeedShowAsync(1);
        var user = await api.SeedUserAsync();
        var gatewayId = "gw_" + Guid.NewGuid().ToString("N");
        var reservationId = await api.WithDbAsync(async db =>
        {
            var reservation = new Reservation
            {
                UserId = user.Id,
                ShowtimeId = show.ShowtimeId,
                Status = ReservationStatus.Pending,
                ExpiresAt = DateTime.UtcNow.AddMinutes(10)
            };
            reservation.Seats.Add(new ReservationSeat
            {
                SeatId = show.SeatIds[0], ShowtimeId = show.ShowtimeId, PriceLocked = 100m
            });
            db.Reservations.Add(reservation);
            db.Payments.Add(new Payment
            {
                Reservation = reservation, Amount = 100m, GatewayPaymentId = gatewayId,
                ReceiptNumber = gatewayId, Status = "Pending"
            });
            await db.SaveChangesAsync();
            return reservation.Id;
        });
        return (reservationId, gatewayId);
    }

    private Task<HttpResponseMessage> PostWebhookAsync(
        string eventType, string gatewayId, string? secret = null, string? failureReason = null)
    {
        var client = api.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/payments/gateway/webhook")
        {
            Content = JsonContent.Create(new { eventType, gatewayPaymentId = gatewayId, failureReason })
        };
        request.Headers.Add("X-Gateway-Secret", secret ?? ApiFixture.WebhookSecret);
        return client.SendAsync(request);
    }

    private static async Task<string?> StatusOf(HttpResponseMessage res)
    {
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("status").GetString();
    }

    private Task<ReservationStatus> ReservationStatusAsync(Guid id) =>
        api.WithDbAsync(db => db.Reservations.Where(r => r.Id == id).Select(r => r.Status).FirstAsync());
}
