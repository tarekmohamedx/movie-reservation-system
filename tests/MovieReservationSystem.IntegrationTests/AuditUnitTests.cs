using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using MovieReservationSystem.Api.Configuration;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure.Payments;
using MovieReservationSystem.Infrastructure.Security;
using Xunit;

namespace MovieReservationSystem.IntegrationTests;
public class AuditUnitTests
{
    [Fact] public void Password_hashes_are_versioned_and_old_hashes_upgrade()
    {
        var salt = new byte[16];
        var old = Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(
            Rfc2898DeriveBytes.Pbkdf2("legacy", salt, 100_000, HashAlgorithmName.SHA256, 32));
        Assert.True(PasswordHasher.Verify("legacy", old));
        Assert.True(PasswordHasher.NeedsRehash(old));
        var current = PasswordHasher.Hash("longer new password");
        Assert.True(PasswordHasher.Verify("longer new password", current));
        Assert.False(PasswordHasher.Verify("wrong", current));
        Assert.False(PasswordHasher.NeedsRehash(current));
        Assert.False(PasswordHasher.Verify("x", "not:a:hash"));
    }
    [Fact] public void Cairo_day_uses_timezone_bounds()
    {
        var winter = CinemaClock.UtcDay(new DateTime(2026,12,1));
        Assert.Equal(new DateTime(2026,11,30,22,0,0,DateTimeKind.Utc), winter.From);
        Assert.Equal(new DateTime(2026,12,1,22,0,0,DateTimeKind.Utc), winter.To);
        var summer = CinemaClock.UtcDay(new DateTime(2026,7,1));
        Assert.Equal(21, summer.From.Hour);
    }
    [Fact] public void Wire_timestamps_are_utc_and_require_an_offset()
    {
        var opts = new JsonSerializerOptions(); opts.Converters.Add(new UtcDateTimeConverter());
        Assert.EndsWith("Z\"", JsonSerializer.Serialize(new DateTime(2026,12,1,10,0,0),opts));
        Assert.Equal(8, JsonSerializer.Deserialize<DateTime>("\"2026-12-01T10:00:00+02:00\"",opts).Hour);
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize<DateTime>("\"2026-12-01T10:00:00\"",opts));
    }
    [Fact] public void Queueing_a_refund_is_not_claiming_completion()
    {
        var p = new Payment { Amount=120 };
        RefundIntent.Queue(p,"cancelled");
        Assert.False(p.IsRefunded); Assert.Equal("Pending",p.RefundStatus);
        RefundIntent.Queue(p,"second"); Assert.Equal("cancelled",p.RefundReason);
    }
    [Theory]
    [InlineData("pending", false)] [InlineData("succeeded", true)] [InlineData("failed", false)]
    public async Task Refund_result_depends_on_provider_status_not_http_status(string status, bool success)
    {
        using var http = new HttpClient(new Handler(status));
        var result = await new StripeClient(http,"sk_test_example").RefundAsync("pi_example",default);
        Assert.Equal(success,result.Success); Assert.Equal(status,result.Status); Assert.Equal("re_example",result.RefundId);
    }
    private sealed class Handler(string status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(
                JsonSerializer.Serialize(new {id="re_example",status})) });
    }
}
