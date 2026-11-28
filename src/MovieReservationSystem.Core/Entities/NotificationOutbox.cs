namespace MovieReservationSystem.Core.Entities;

/// <summary>
/// C36: durable notification queue. A row is written in the same transaction as the
/// change that caused it; the delivery worker marks it Sent/Failed afterwards.
/// </summary>
public class NotificationOutbox
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Type { get; set; } = string.Empty;
    public string Recipient { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
    public string Status { get; set; } = "Pending"; // Pending | Sent | Failed
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}
