namespace MovieReservationSystem.Core.Services;

/// <summary>
/// Derived U10 adapter boundary (D22): Sprint 13 uses the local sandbox implementation.
/// The real provider remains a separate human decision (U10 stays open).
/// </summary>
public interface IPaymentGateway
{
    Task<PaymentGatewayChargeResult> ChargeAsync(PaymentGatewayChargeRequest request, CancellationToken ct);
    Task<PaymentGatewayRefundResult> RefundAsync(PaymentGatewayRefundRequest request, CancellationToken ct);
}

public record PaymentGatewayChargeRequest(
    Guid ReservationId,
    decimal Amount,
    string Currency,
    string IdempotencyKey);

public record PaymentGatewayChargeResult(
    bool Success,
    string? GatewayPaymentId,
    string? FailureReason);

public record PaymentGatewayRefundRequest(
    string GatewayPaymentId,
    decimal Amount,
    string Currency,
    string? ProviderRefundId = null);

public record PaymentGatewayRefundResult(
    bool Success,
    string? FailureReason,
    string? RefundId = null,
    string Status = "succeeded");
