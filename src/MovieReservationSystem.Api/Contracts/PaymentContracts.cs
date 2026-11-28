namespace MovieReservationSystem.Api.Contracts;

/// <summary>Phase-1 offline receipt: an admin records that payment was received.</summary>
public record PaymentReceiveRequest(
    string ReceiptNumber,
    decimal Amount,
    string? Currency,
    string? Note);

public record PaymentFailRequest(string Reason);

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
    DateTime? RefundedAt);
