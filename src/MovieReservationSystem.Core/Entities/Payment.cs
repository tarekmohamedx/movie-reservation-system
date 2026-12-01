namespace MovieReservationSystem.Core.Entities;

/// <summary>
/// Phase-1 offline payment record (U10): a receipt is recorded as received by an admin,
/// or a failed attempt is recorded with its reason (C26). U8 full refunds are recorded
/// on the original payment (offline phase 1; reversal/dispute handling remains open).
/// </summary>
public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public string Status { get; set; } = "Received"; // Received | Failed
    public string ReceiptNumber { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string? FailureReason { get; set; }
    public Guid? RecordedByUserId { get; set; }
    public User? RecordedByUser { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // U8: full refund to the original payment (offline receipts, phase 1).
    public bool IsRefunded { get; set; }
    public decimal? RefundedAmount { get; set; }
    public DateTime? RefundedAt { get; set; }
    public string? RefundReason { get; set; }

    // Durable refund intent; completed only after the provider reports succeeded.
    public string? RefundStatus { get; set; }
    public string? ProviderRefundId { get; set; }
    public DateTime? RefundRetryAt { get; set; }
    public string? RefundError { get; set; }

    // U10/D22: identifier used by the gateway adapter and its webhook callbacks.
    public string? GatewayPaymentId { get; set; }

    // U8/D23: dispute state on the original payment (Opened | Resolved).
    public string? DisputeStatus { get; set; }
    public string? DisputeReason { get; set; }
    public DateTime? DisputedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
