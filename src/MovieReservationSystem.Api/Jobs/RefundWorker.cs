using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MovieReservationSystem.Api.Configuration;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure.Concurrency;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Jobs;

/// <summary>Durable refund retry/reconciliation. Claim is committed before external I/O.
/// Stripe uses one idempotency key per intent, so a crash after success is retry-safe.</summary>
public sealed class RefundWorker(IServiceScopeFactory scopes, ILogger<RefundWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await ProcessOnceAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Refund processing failed; durable request will retry."); }
        }
    }

    public async Task ProcessOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MovieReservationDbContext>();
        Payment? payment;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await BookingLock.AcquireAsync(db, ct);
            var now = DateTime.UtcNow;
            var stripeEnabled = string.Equals(scope.ServiceProvider.GetRequiredService<IOptions<PaymentGatewayOptions>>()
                .Value.Provider, "Stripe", StringComparison.OrdinalIgnoreCase);
            payment = await db.Payments.Where(p => !p.IsRefunded && p.RefundStatus != null
                && p.RefundStatus != "Failed" && p.RefundRetryAt <= now
                && (stripeEnabled || p.GatewayPaymentId == null || !p.GatewayPaymentId.StartsWith("pi_")))
                .OrderBy(p => p.RefundRetryAt).FirstOrDefaultAsync(ct);
            if (payment is null) return;
            // Lease the request. Another worker can recover it if this process dies.
            payment.RefundRetryAt = now.AddMinutes(2);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        PaymentGatewayRefundResult result;
        if (string.IsNullOrWhiteSpace(payment.GatewayPaymentId))
            result = new(true, null); // Explicitly offline receipt, no provider charge.
        else if (payment.GatewayPaymentId.StartsWith("sandbox_", StringComparison.Ordinal))
            result = new(true, null);
        else
            result = await scope.ServiceProvider.GetRequiredService<IPaymentGateway>().RefundAsync(
                new(payment.GatewayPaymentId, payment.Amount, payment.Currency, payment.ProviderRefundId), ct);
        payment.ProviderRefundId = result.RefundId ?? payment.ProviderRefundId;
        payment.RefundError = result.FailureReason is { Length: > 500 } e ? e[..500] : result.FailureReason;
        if (result.Success && result.Status == "succeeded")
        {
            payment.IsRefunded = true;
            payment.RefundedAmount = payment.Amount;
            payment.RefundedAt = DateTime.UtcNow;
            payment.RefundStatus = "Succeeded";
            payment.RefundRetryAt = null;
        }
        else if (result.Status is "failed" or "canceled")
        {
            payment.RefundStatus = "Failed"; // Requires operator review, not a false completion.
            payment.RefundRetryAt = null;
            logger.LogError("Provider refund needs review for payment {PaymentId}", payment.Id);
        }
        else
        {
            payment.RefundStatus = "Pending";
            payment.RefundRetryAt = DateTime.UtcNow.AddMinutes(2);
        }
        await db.SaveChangesAsync(ct);
    }
}
