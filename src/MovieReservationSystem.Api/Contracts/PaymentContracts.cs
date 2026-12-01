namespace MovieReservationSystem.Api.Contracts;

/// <summary>Phase-1 offline receipt: an admin records that payment was received.</summary>
public record PaymentReceiveRequest(
    string ReceiptNumber,
    decimal Amount,
    string? Currency,
    string? Note);

public record PaymentFailRequest(string Reason);

/// <summary>U10/D22: user charge request through the derived gateway adapter.</summary>
public record PaymentChargeRequest(string? IdempotencyKey, string? Currency);

public record PaymentChargeResponse(
    Guid ReservationId,
    string Status,
    bool IsConfirmed,
    string? FailureReason,
    PaymentResponse? Payment);

/// <summary>U10/D22: adapter callback payload (real-provider details remain open).</summary>
public record GatewayWebhookEvent(
    string EventType,
    string GatewayPaymentId,
    string? FailureReason);

public record PaymentDisputeRequest(string Reason);

public record PaymentResolveRequest(bool Refund, string? Note);

public record PaymentResponse(
    Guid Id,
    Guid ReservationId,
    decimal Amount,
    string Currency,
    string Status,
    string? ReceiptNumber,
    string? FailureReason,
    DateTime ReceivedAt,
    bool IsRefunded,
    decimal? RefundedAmount,
    DateTime? RefundedAt,
    string? DisputeStatus,
    string? DisputeReason,
    DateTime? DisputedAt,
    DateTime? ResolvedAt,
    string? GatewayPaymentId,
    string? RefundReason,
    string? RefundStatus,
    string? ProviderRefundId,
    string? RefundError);

/// <summary>U8/D23: admin dispute list item, projected directly from the database.</summary>
public record PaymentDisputeItem(
    Guid PaymentId,
    Guid ReservationId,
    string Username,
    string MovieTitle,
    decimal Amount,
    string Currency,
    string Status,
    string? DisputeStatus,
    string? DisputeReason,
    DateTime? DisputedAt,
    DateTime? ResolvedAt,
    bool IsRefunded,
    string? GatewayPaymentId);

/// <summary>Sprint 16: Stripe Checkout redirect target for a pending reservation.</summary>
public record CheckoutSessionResponse(Guid ReservationId, string SessionId, string Url);
