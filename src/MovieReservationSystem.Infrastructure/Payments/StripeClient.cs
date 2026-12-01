using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MovieReservationSystem.Core.Services;

namespace MovieReservationSystem.Infrastructure.Payments;

public record StripeCheckoutRequest(
    Guid ReservationId,
    decimal Amount,
    string Currency,
    string Description,
    string SuccessUrl,
    string CancelUrl,
    string? CustomerEmail);

public record StripeCheckoutResult(bool Success, string? SessionId, string? Url, string? Error);

/// <summary>
/// Minimal Stripe REST client (Checkout Session, refund, webhook signature check).
/// Raw HTTP keeps the project free of an extra package. Test-mode keys (sk_test_) only.
/// </summary>
public sealed class StripeClient
{
    private readonly HttpClient _http;
    private readonly string _secretKey;

    public StripeClient(HttpClient http, string secretKey)
    {
        _http = http;
        _secretKey = secretKey;
        _http.BaseAddress ??= new Uri("https://api.stripe.com/");
    }

    public bool IsTestKey => _secretKey.StartsWith("sk_test_", StringComparison.Ordinal)
        || _secretKey.StartsWith("rk_test_", StringComparison.Ordinal);

    /// <summary>Stripe amounts are integers in the currency's minor unit (2 decimals here).</summary>
    public static long ToMinorUnits(decimal amount) =>
        (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    public async Task<StripeCheckoutResult> CreateCheckoutSessionAsync(
        StripeCheckoutRequest r, CancellationToken ct)
    {
        var form = new List<KeyValuePair<string, string>>
        {
            new("mode", "payment"),
            new("allowed_payment_method_types[0]", "card"),
            new("client_reference_id", r.ReservationId.ToString()),
            new("success_url", r.SuccessUrl),
            new("cancel_url", r.CancelUrl),
            new("line_items[0][quantity]", "1"),
            new("line_items[0][price_data][currency]", r.Currency.ToLowerInvariant()),
            new("line_items[0][price_data][unit_amount]",
                ToMinorUnits(r.Amount).ToString(CultureInfo.InvariantCulture)),
            new("line_items[0][price_data][product_data][name]", r.Description),
            new("metadata[reservation_id]", r.ReservationId.ToString()),
            new("payment_intent_data[metadata][reservation_id]", r.ReservationId.ToString()),
        };
        if (!string.IsNullOrWhiteSpace(r.CustomerEmail))
            form.Add(new("customer_email", r.CustomerEmail!));

        using var req = NewRequest(HttpMethod.Post, "v1/checkout/sessions", form);
        // One session per reservation and amount: a repeated click reuses Stripe's result.
        req.Headers.Add("Idempotency-Key",
            $"checkout-{r.ReservationId}-{ToMinorUnits(r.Amount)}");
        using var resp = await _http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            return new StripeCheckoutResult(false, null, null, ExtractError(body));

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        return new StripeCheckoutResult(
            true, root.GetProperty("id").GetString(), root.GetProperty("url").GetString(), null);
    }

    public async Task<PaymentGatewayRefundResult> RefundAsync(
        string paymentIntentId, CancellationToken ct, string? refundId = null)
    {
        if (string.IsNullOrWhiteSpace(paymentIntentId) || !paymentIntentId.StartsWith("pi_", StringComparison.Ordinal))
            return new PaymentGatewayRefundResult(false, "No Stripe payment intent id on this payment");

        using var req = refundId is null
            ? NewRequest(HttpMethod.Post, "v1/refunds", new[] { new KeyValuePair<string, string>("payment_intent", paymentIntentId) })
            : NewRequest(HttpMethod.Get, "v1/refunds/" + Uri.EscapeDataString(refundId), Array.Empty<KeyValuePair<string,string>>());
        if (refundId is null) req.Headers.Add("Idempotency-Key", "refund-" + paymentIntentId);
        using var resp = await _http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) return new(false, ExtractError(body), refundId, "retry");
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var status = root.GetProperty("status").GetString() ?? "pending";
        return new(status == "succeeded", status == "failed" ? "Provider refund failed." : null,
            root.GetProperty("id").GetString(), status);
    }

    /// <summary>
    /// Verifies a Stripe-Signature header (t=...,v1=...): HMAC-SHA256 of "{t}.{payload}"
    /// with the endpoint signing secret, within a tolerance window.
    /// </summary>
    public static bool VerifySignature(
        string payload, string signatureHeader, string signingSecret,
        DateTimeOffset now, TimeSpan tolerance)
    {
        if (string.IsNullOrEmpty(signatureHeader) || string.IsNullOrEmpty(signingSecret)) return false;

        string? timestamp = null;
        var signatures = new List<string>();
        foreach (var part in signatureHeader.Split(','))
        {
            var kv = part.Split('=', 2);
            if (kv.Length != 2) continue;
            if (kv[0].Trim() == "t") timestamp = kv[1].Trim();
            else if (kv[0].Trim() == "v1") signatures.Add(kv[1].Trim());
        }
        if (timestamp is null || signatures.Count == 0) return false;
        if (!long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var ts)) return false;
        if (ts < 0 || ts > 253402300799) return false;
        if (Math.Abs((now - DateTimeOffset.FromUnixTimeSeconds(ts)).TotalSeconds) > tolerance.TotalSeconds)
            return false;

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(signingSecret));
        var expected = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{timestamp}.{payload}"));
        foreach (var sig in signatures)
        {
            byte[] provided;
            try { provided = Convert.FromHexString(sig); }
            catch (FormatException) { continue; }
            if (CryptographicOperations.FixedTimeEquals(expected, provided)) return true;
        }
        return false;
    }

    private HttpRequestMessage NewRequest(
        HttpMethod method, string path, IEnumerable<KeyValuePair<string, string>> form)
    {
        if (!IsTestKey) throw new InvalidOperationException("Only Stripe test keys are allowed.");
        var req = new HttpRequestMessage(method, path) { Content = new FormUrlEncodedContent(form) };
        req.Headers.Add("Stripe-Version", "2026-11-18.endive");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _secretKey);
        return req;
    }

    private static string ExtractError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var e)
                && e.TryGetProperty("message", out var m))
                return m.GetString() ?? "Stripe error";
        }
        catch (JsonException) { }
        return "Stripe error";
    }
}

/// <summary>Refunds go to Stripe; charges happen on Stripe's hosted Checkout page instead.</summary>
public sealed class StripePaymentGateway : IPaymentGateway
{
    private readonly StripeClient _client;
    public StripePaymentGateway(StripeClient client) => _client = client;

    public Task<PaymentGatewayChargeResult> ChargeAsync(
        PaymentGatewayChargeRequest request, CancellationToken ct) =>
        Task.FromResult(new PaymentGatewayChargeResult(
            false, null, "Card payments use Stripe Checkout (POST /payments/{id}/checkout)."));

    public Task<PaymentGatewayRefundResult> RefundAsync(
        PaymentGatewayRefundRequest request, CancellationToken ct) =>
        _client.RefundAsync(request.GatewayPaymentId, ct, request.ProviderRefundId);
}
