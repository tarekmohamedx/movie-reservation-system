using MovieReservationSystem.Core.Entities;
namespace MovieReservationSystem.Core.Services;
public static class RefundIntent
{
    public static void Queue(Payment payment, string reason)
    {
        if (payment.IsRefunded || payment.RefundStatus is not null) return;
        payment.RefundReason = reason;
        payment.RefundStatus = "Pending";
        payment.RefundRetryAt = DateTime.UtcNow;
    }
}
