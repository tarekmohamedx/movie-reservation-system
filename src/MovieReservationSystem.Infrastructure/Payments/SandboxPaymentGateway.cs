using MovieReservationSystem.Core.Services;

namespace MovieReservationSystem.Infrastructure.Payments;

/// <summary>
/// Derived local/sandbox adapter for U10 (D22): charges succeed unless the idempotency
/// key starts with the configured decline prefix; refunds always succeed. Choosing a
/// real provider is a separate human decision — U10 remains open.
/// </summary>
public sealed class SandboxPaymentGateway : IPaymentGateway
{
    private readonly string _forceDeclinePrefix;

    public SandboxPaymentGateway(string forceDeclinePrefix = "fail") =>
        _forceDeclinePrefix = forceDeclinePrefix;

    public Task<PaymentGatewayChargeResult> ChargeAsync(
        PaymentGatewayChargeRequest request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var key = request.IdempotencyKey ?? string.Empty;

        if (_forceDeclinePrefix.Length > 0
            && key.StartsWith(_forceDeclinePrefix, StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(new PaymentGatewayChargeResult(
                false, null, "Sandbox declined the charge"));

        // Deterministic id for the same key (and short enough for Payments.GatewayPaymentId).
        var gatewayPaymentId = "sandbox_" + key;
        return Task.FromResult(new PaymentGatewayChargeResult(
            true, Truncate(gatewayPaymentId, 100), null));
    }

    public Task<PaymentGatewayRefundResult> RefundAsync(
        PaymentGatewayRefundRequest request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new PaymentGatewayRefundResult(true, null));
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
