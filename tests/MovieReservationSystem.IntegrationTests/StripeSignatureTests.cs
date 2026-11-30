using System.Security.Cryptography;
using System.Text;
using MovieReservationSystem.Infrastructure.Payments;
using Xunit;

namespace MovieReservationSystem.IntegrationTests;

/// <summary>Pure unit tests (no Docker): Stripe webhook signature check and amounts.</summary>
public class StripeSignatureTests
{
    private const string Secret = "whsec_test_secret";
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    private static string Header(string payload, long ts, string secret = Secret)
    {
        using var h = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var sig = Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes($"{ts}.{payload}"))).ToLowerInvariant();
        return $"t={ts},v1={sig}";
    }

    [Fact]
    public void Valid_signature_passes() =>
        Assert.True(StripeClient.VerifySignature("{\"a\":1}", Header("{\"a\":1}", 1_800_000_000), Secret, Now, TimeSpan.FromMinutes(5)));

    [Fact]
    public void Tampered_body_fails() =>
        Assert.False(StripeClient.VerifySignature("{\"a\":2}", Header("{\"a\":1}", 1_800_000_000), Secret, Now, TimeSpan.FromMinutes(5)));

    [Fact]
    public void Wrong_secret_fails() =>
        Assert.False(StripeClient.VerifySignature("{}", Header("{}", 1_800_000_000, "whsec_other"), Secret, Now, TimeSpan.FromMinutes(5)));

    [Fact]
    public void Old_timestamp_fails() =>
        Assert.False(StripeClient.VerifySignature("{}", Header("{}", 1_799_999_000), Secret, Now, TimeSpan.FromMinutes(5)));

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("t=abc,v1=zz")]
    public void Malformed_header_fails(string header) =>
        Assert.False(StripeClient.VerifySignature("{}", header, Secret, Now, TimeSpan.FromMinutes(5)));

    [Theory]
    [InlineData(120.00, 12000)]
    [InlineData(99.995, 10000)]
    public void Amounts_convert_to_minor_units(double amount, long expected) =>
        Assert.Equal(expected, StripeClient.ToMinorUnits((decimal)amount));
}
