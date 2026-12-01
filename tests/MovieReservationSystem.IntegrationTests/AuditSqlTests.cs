using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MovieReservationSystem.Api.Configuration;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure.Persistence;
using Xunit;

namespace MovieReservationSystem.IntegrationTests;
[Collection("api")]
public class AuditSqlTests(ApiFixture api)
{
    private const string Secret = "whsec_audit_local";
    private WebApplicationFactory<Program> StripeFactory() => new WebApplicationFactory<Program>()
        .WithWebHostBuilder(b=>b.UseEnvironment("Development").ConfigureServices(s=>
        {
            s.PostConfigure<PaymentGatewayOptions>(o=>o.Provider="Stripe");
            s.PostConfigure<StripeOptions>(o=>o.WebhookSecret=Secret);
            s.AddScoped<IPaymentGateway>(_=>new FakeRefundGateway());
        }));
    private sealed class FakeRefundGateway : IPaymentGateway
    {
        public Task<PaymentGatewayChargeResult> ChargeAsync(PaymentGatewayChargeRequest r,CancellationToken c)=>throw new NotSupportedException();
        public Task<PaymentGatewayRefundResult> RefundAsync(PaymentGatewayRefundRequest r,CancellationToken c)=>
            Task.FromResult(new PaymentGatewayRefundResult(true,null,"re_audit","succeeded"));
    }
    private static HttpRequestMessage Webhook(Guid reservation,string intent)
    {
        var body=JsonSerializer.Serialize(new {type="checkout.session.completed",livemode=false,data=new { @object=new {
            payment_status="paid",payment_intent=intent,client_reference_id=reservation.ToString(),amount_total=10000,currency="egp" } }});
        var ts=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var signature=Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret),Encoding.UTF8.GetBytes($"{ts}.{body}")));
        var req=new HttpRequestMessage(HttpMethod.Post,"/payments/stripe/webhook") {Content=new StringContent(body,Encoding.UTF8,"application/json")};
        req.Headers.Add("Stripe-Signature",$"t={ts},v1={signature}");return req;
    }
    private async Task<(HttpClient Client, Guid Reservation, Guid Showtime)> Book()
    {
        var show=await api.SeedShowAsync(5);var user=await api.SeedUserAsync();var client=api.CreateClient();
        client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",api.TokenFor(user));
        var response=await client.PostAsJsonAsync("/reservations",new {showtimeId=show.ShowtimeId,seatIds=new[]{show.SeatIds[0]}});
        Assert.Equal(HttpStatusCode.Created,response.StatusCode);
        var json=await response.Content.ReadFromJsonAsync<JsonElement>();return(client,json.GetProperty("id").GetGuid(),show.ShowtimeId);
    }
    [Fact] public async Task Cancel_racing_paid_webhook_always_leaves_a_refund_intent()
    {
        var (client,id,_)=await Book();using var factory=StripeFactory();using var stripe=factory.CreateClient();
        var intent="pi_"+Guid.NewGuid().ToString("N");
        var results=await Task.WhenAll(client.DeleteAsync("/reservations/"+id),stripe.SendAsync(Webhook(id,intent)));
        Assert.All(results,r=>Assert.True(r.IsSuccessStatusCode));
        await api.WithDbAsync(async db=>
        {
            var r=await db.Reservations.Include(r=>r.Seats).SingleAsync(r=>r.Id==id);
            var p=await db.Payments.SingleAsync(p=>p.GatewayPaymentId==intent);
            Assert.Equal(ReservationStatus.Cancelled,r.Status);Assert.All(r.Seats,s=>Assert.NotNull(s.ReleasedAt));
            Assert.NotNull(p.RefundStatus);return 0;
        });
        // Concurrent replays must not create another receipt.
        await Task.WhenAll(stripe.SendAsync(Webhook(id,intent)),stripe.SendAsync(Webhook(id,intent)));
        Assert.Equal(1,await api.WithDbAsync(db=>db.Payments.CountAsync(p=>p.GatewayPaymentId==intent)));
    }
    [Fact] public async Task Admin_showtime_cancel_queues_provider_refund_and_worker_completes_it()
    {
        var (_,id,showtime)=await Book();using var factory=StripeFactory();using var stripe=factory.CreateClient();
        var intent="pi_"+Guid.NewGuid().ToString("N");Assert.True((await stripe.SendAsync(Webhook(id,intent))).IsSuccessStatusCode);
        var admin=await api.SeedUserAsync();admin.Role=Role.Admin;
        stripe.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",api.TokenFor(admin));
        Assert.True((await stripe.PostAsync($"/showtimes/{showtime}/cancel",null)).IsSuccessStatusCode);
        await api.WithDbAsync(async db=> {var p=await db.Payments.SingleAsync(p=>p.ReservationId==id);
            Assert.True(p.RefundStatus is "Pending" or "Succeeded"); return 0;});
        // Worker is hosted in this Stripe factory and uses the fake provider, no external money.
        for(var i=0;i<40;i++)
        {
            if(await api.WithDbAsync(db=>db.Payments.AnyAsync(p=>p.ReservationId==id && p.IsRefunded)))return;
            await Task.Delay(500);
        }
        Assert.Fail("Durable refund was not completed by the worker.");
    }
    [Fact] public async Task Booking_cannot_survive_concurrent_showtime_cancel()
    {
        var show=await api.SeedShowAsync();var user=await api.SeedUserAsync();var admin=await api.SeedUserAsync();admin.Role=Role.Admin;
        using var book=api.CreateClient();using var cancel=api.CreateClient();
        book.DefaultRequestHeaders.Authorization=new("Bearer",api.TokenFor(user));cancel.DefaultRequestHeaders.Authorization=new("Bearer",api.TokenFor(admin));
        await Task.WhenAll(book.PostAsJsonAsync("/reservations",new{showtimeId=show.ShowtimeId,seatIds=new[]{show.SeatIds[0]}}),
            cancel.PostAsync($"/showtimes/{show.ShowtimeId}/cancel",null));
        Assert.Equal(0,await api.WithDbAsync(db=>db.Reservations.CountAsync(r=>r.ShowtimeId==show.ShowtimeId && (r.Status==ReservationStatus.Pending || r.Status==ReservationStatus.Confirmed))));
    }
    [Fact] public async Task Fourth_active_hold_is_rejected_and_cancellation_frees_quota()
    {
        var show=await api.SeedShowAsync(5);var user=await api.SeedUserAsync();using var client=api.CreateClient();
        client.DefaultRequestHeaders.Authorization=new("Bearer",api.TokenFor(user));
        Guid first=Guid.Empty;
        for(var i=0;i<3;i++)
        {
            var response=await client.PostAsJsonAsync("/reservations",new{showtimeId=show.ShowtimeId,seatIds=new[]{show.SeatIds[i]}});
            Assert.Equal(HttpStatusCode.Created,response.StatusCode);
            if(i==0)first=(await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }
        var fourth=await client.PostAsJsonAsync("/reservations",new{showtimeId=show.ShowtimeId,seatIds=new[]{show.SeatIds[3]}});
        Assert.Equal(HttpStatusCode.TooManyRequests,fourth.StatusCode);
        Assert.True((await client.DeleteAsync("/reservations/"+first)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Created,(await client.PostAsJsonAsync("/reservations",new{showtimeId=show.ShowtimeId,seatIds=new[]{show.SeatIds[3]}})).StatusCode);
    }
    [Fact] public async Task Signup_rejects_short_password_and_login_is_rate_limited()
    {
        using var factory=StripeFactory();using var client=factory.CreateClient();
        var r=await client.PostAsJsonAsync("/account/signup",new{username="audit"+Guid.NewGuid().ToString("N"),email="audit@example.com",password="short"});
        Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);
        var responses=new List<HttpResponseMessage>();
        for(var i=0;i<12;i++)responses.Add(await client.PostAsJsonAsync("/account/login",new{usernameOrEmail="missing",password="incorrect"}));
        Assert.Contains(responses,x=>x.StatusCode==HttpStatusCode.TooManyRequests);
    }
}
