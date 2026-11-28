namespace MovieReservationSystem.Core.Services;

/// <summary>Phase-1 offline receipt rules (U3, U10, C26).</summary>
public static class PaymentService
{
    public const string Received = "Received";
    public const string Failed = "Failed";
    public const string DisputeOpened = "Opened";
    public const string DisputeResolved = "Resolved";

    public static (bool Ok, string? Error) ValidateReceipt(string? receiptNumber, decimal amount)
    {
        if (string.IsNullOrWhiteSpace(receiptNumber))
            return (false, "ReceiptNumber is required.");

        if (receiptNumber.Trim().Length > 100)
            return (false, "ReceiptNumber cannot exceed 100 characters.");

        if (amount <= 0)
            return (false, "Amount must be greater than 0.");

        return (true, null);
    }

    public static (bool Ok, string? Error) ValidateFailure(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return (false, "A failure reason is required.");

        if (reason.Trim().Length > 500)
            return (false, "Failure reason cannot exceed 500 characters.");

        return (true, null);
    }

    /// <summary>A hold may only be confirmed before its 10-minute expiry (C25/U3).</summary>
    public static bool HoldStillValid(DateTime? expiresAtUtc, DateTime nowUtc) =>
        expiresAtUtc is not null && expiresAtUtc.Value > nowUtc;
}
