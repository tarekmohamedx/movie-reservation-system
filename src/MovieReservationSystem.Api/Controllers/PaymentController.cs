using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MovieReservationSystem.Api.Configuration;
using MovieReservationSystem.Api.Contracts;
using MovieReservationSystem.Core.Entities;
using MovieReservationSystem.Core.Services;
using MovieReservationSystem.Infrastructure.Payments;
using MovieReservationSystem.Infrastructure.Persistence;

namespace MovieReservationSystem.Api.Controllers;

[ApiController]
[Route("payments")]
[Authorize]
public class PaymentController : ControllerBase
{
    private readonly MovieReservationDbContext _db;
    private readonly IPaymentGateway _gateway;
    private readonly PaymentGatewayOptions _gatewayOptions;
    private readonly StripeClient _stripe;
    private readonly StripeOptions _stripeOptions;

    public PaymentController(
        MovieReservationDbContext db,
        IPaymentGateway gateway,
        IOptions<PaymentGatewayOptions> gatewayOptions,
        StripeClient stripe,
        IOptions<StripeOptions> stripeOptions)
    {
        _db = db;
        _gateway = gateway;
        _gatewayOptions = gatewayOptions.Value;
        _stripe = stripe;
        _stripeOptions = stripeOptions.Value;
    }

    private bool StripeEnabled =>
        string.Equals(_gatewayOptions.Provider, "Stripe", StringComparison.OrdinalIgnoreCase);

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>C28: payment details for a ticket (owner or admin).</summary>
    [HttpGet("{reservationId:guid}")]
    public async Task<IActionResult> Get(Guid reservationId, CancellationToken ct)
    {
        var userId = CurrentUserId;
        var isAdmin = User.IsInRole("Admin");
        var reservation = await _db.Reservations
            .Where(r => r.Id == reservationId && (r.UserId == userId || isAdmin))
            .Select(r => r.Id)
            .FirstOrDefaultAsync(ct);
        if (reservation == Guid.Empty) return NotFound(new { error = "Reservation not found." });

        var payments = await _db.Payments
            .Where(p => p.ReservationId == reservationId)
            .OrderByDescending(p => p.ReceivedAt)
            .Select(p => Project(p))
            .ToListAsync(ct);

        return Ok(payments);
    }

    /// <summary>
    /// U3/U10 phase 1: an admin records an offline receipt; only then is the reservation
    /// promoted from Pending to Confirmed. Conditional updates keep this safe against
    /// the expiry worker.
    /// </summary>
    [HttpPost("{reservationId:guid}/receive")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Receive(
        Guid reservationId, [FromBody] PaymentReceiveRequest request, CancellationToken ct)
    {
        var (ok, error) = PaymentService.ValidateReceipt(request.ReceiptNumber, request.Amount);
        if (!ok) return BadRequest(new { error });

        var currency = string.IsNullOrWhiteSpace(request.Currency)
            ? null
            : request.Currency.Trim().ToUpperInvariant();
        if (currency is not null && currency.Length != 3)
            return BadRequest(new { error = "Currency must be a 3-letter code (e.g. EGP)." });

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var reservation = await _db.Reservations
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == reservationId, ct);
        if (reservation is null) return NotFound(new { error = "Reservation not found." });

        var now = DateTime.UtcNow;
        if (reservation.Status == ReservationStatus.Confirmed)
            return Conflict(new { error = "Reservation is already confirmed." });
        if (reservation.Status == ReservationStatus.Expired
            || (reservation.Status == ReservationStatus.Pending
                && !PaymentService.HoldStillValid(reservation.ExpiresAt, now)))
        {
            await ExpireIfPendingAsync(reservationId, now, ct);
            await tx.CommitAsync(ct);
            return Conflict(new { error = "The 10-minute hold expired; seats were released." });
        }
        if (reservation.Status != ReservationStatus.Pending)
            return BadRequest(new { error = $"Cannot confirm a {reservation.Status} reservation." });

        // Atomic conditional UPDATE: if the expiry worker won the race, this affects 0 rows.
        var updated = await _db.Reservations
            .Where(r => r.Id == reservationId && r.Status == ReservationStatus.Pending && r.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Confirmed), ct);
        if (updated == 0)
        {
            await tx.RollbackAsync(ct);
            return Conflict(new { error = "The hold is no longer active. Refresh the reservation." });
        }

        currency ??= await _db.Showtimes
            .Where(s => s.Id == reservation.ShowtimeId)
            .Select(s => s.Currency)
            .FirstAsync(ct);

        var payment = new Payment
        {
            ReservationId = reservationId,
            Amount = request.Amount,
            Currency = currency,
            Status = PaymentService.Received,
            ReceiptNumber = request.ReceiptNumber.Trim(),
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            RecordedByUserId = CurrentUserId,
            ReceivedAt = now
        };
        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return CreatedAtAction(nameof(Get), new { reservationId }, Project(payment));
    }

    /// <summary>
    /// C26: a failed payment expires the reservation and releases its seats (D6);
    /// the failure is kept for the C35/U13 report.
    /// </summary>
    [HttpPost("{reservationId:guid}/fail")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Fail(
        Guid reservationId, [FromBody] PaymentFailRequest request, CancellationToken ct)
    {
        var (ok, error) = PaymentService.ValidateFailure(request.Reason);
        if (!ok) return BadRequest(new { error });

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var reservation = await _db.Reservations
            .Include(r => r.Seats)
            .FirstOrDefaultAsync(r => r.Id == reservationId, ct);
        if (reservation is null) return NotFound(new { error = "Reservation not found." });
        if (reservation.Status != ReservationStatus.Pending)
            return BadRequest(new { error = $"Only a Pending reservation can fail payment (status: {reservation.Status})." });

        var now = DateTime.UtcNow;
        var updated = await _db.Reservations
            .Where(r => r.Id == reservationId && r.Status == ReservationStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Expired), ct);
        if (updated == 0)
        {
            await tx.RollbackAsync(ct);
            return Conflict(new { error = "The reservation status changed. Refresh and retry." });
        }

        ReleaseSeats(reservation, now);
        var payment = new Payment
        {
            ReservationId = reservationId,
            Amount = reservation.Seats.Sum(s => s.PriceLocked),
            Currency = await _db.Showtimes
                .Where(s => s.Id == reservation.ShowtimeId)
                .Select(s => s.Currency)
                .FirstAsync(ct),
            Status = PaymentService.Failed,
            FailureReason = request.Reason.Trim(),
            RecordedByUserId = CurrentUserId,
            ReceivedAt = now
        };
        _db.Payments.Add(payment);
        await RecordAttemptAsync(reservation, BookingFailureReason.PaymentFailed, now, ct);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Ok(Project(payment));
    }

    /// <summary>
    /// U10/D22: charge through the derived gateway adapter. Success confirms the hold;
    /// a decline expires it and records the failure for C35/U13. Phase-1 offline
    /// /receive and /fail endpoints are retained.
    /// </summary>
    [HttpPost("{reservationId:guid}/charge")]
    public async Task<IActionResult> Charge(
        Guid reservationId, [FromBody] PaymentChargeRequest request, CancellationToken ct)
    {
        if (StripeEnabled)
            return BadRequest(new { error = "Card payments use Stripe Checkout. Call /payments/{id}/checkout." });

        var userId = CurrentUserId;
        var isAdmin = User.IsInRole("Admin");

        string? currency = null;
        if (!string.IsNullOrWhiteSpace(request.Currency))
        {
            currency = request.Currency.Trim().ToUpperInvariant();
            if (currency.Length != 3)
                return BadRequest(new { error = "Currency must be a 3-letter code (e.g. EGP)." });
        }

        var reservation = await _db.Reservations
            .AsNoTracking()
            .Include(r => r.Showtime)
            .Include(r => r.Seats)
            .FirstOrDefaultAsync(r => r.Id == reservationId && (r.UserId == userId || isAdmin), ct);
        if (reservation is null) return NotFound(new { error = "Reservation not found." });

        var now = DateTime.UtcNow;
        if (reservation.Status == ReservationStatus.Confirmed)
            return Conflict(new { error = "Reservation is already confirmed." });
        if (reservation.Status == ReservationStatus.Expired
            || (reservation.Status == ReservationStatus.Pending
                && !PaymentService.HoldStillValid(reservation.ExpiresAt, now)))
        {
            await ExpireIfPendingAsync(reservationId, now, ct);
            return Conflict(new { error = "The 10-minute hold expired; seats were released." });
        }
        if (reservation.Status != ReservationStatus.Pending)
            return Conflict(new { error = $"Cannot charge a {reservation.Status} reservation." });

        currency ??= reservation.Showtime.Currency;
        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? reservationId.ToString()
            : request.IdempotencyKey.Trim();
        // C29/D21: charge the price locked into the seats at booking time, not a
        // later showtime price change.
        var amount = reservation.Seats.Sum(s => s.PriceLocked);

        var charge = await _gateway.ChargeAsync(
            new PaymentGatewayChargeRequest(reservationId, amount, currency, idempotencyKey), ct);

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var tracked = await _db.Reservations
            .Include(r => r.Seats)
            .FirstAsync(r => r.Id == reservationId, ct);
        now = DateTime.UtcNow;
        if (tracked.Status != ReservationStatus.Pending)
        {
            await tx.RollbackAsync(ct);
            return Conflict(new { error = "The reservation is no longer pending. Refresh and retry." });
        }
        if (!PaymentService.HoldStillValid(tracked.ExpiresAt, now))
        {
            await tx.RollbackAsync(ct);
            await ExpireIfPendingAsync(reservationId, now, ct);
            return Conflict(new { error = "The 10-minute hold expired; seats were released." });
        }

        Payment payment;
        if (charge.Success)
        {
            var updated = await _db.Reservations
                .Where(r => r.Id == reservationId && r.Status == ReservationStatus.Pending && r.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Confirmed), ct);
            if (updated == 0)
            {
                await tx.RollbackAsync(ct);
                return Conflict(new { error = "The hold is no longer active. Refresh the reservation." });
            }

            var gatewayPaymentId = charge.GatewayPaymentId ?? string.Empty;
            payment = new Payment
            {
                ReservationId = reservationId,
                Amount = amount,
                Currency = currency,
                Status = PaymentService.Received,
                ReceiptNumber = Truncate(gatewayPaymentId, 100),
                Note = "Sandbox gateway charge",
                GatewayPaymentId = gatewayPaymentId,
                RecordedByUserId = userId,
                ReceivedAt = now
            };
        }
        else
        {
            var updated = await _db.Reservations
                .Where(r => r.Id == reservationId && r.Status == ReservationStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Expired), ct);
            if (updated == 0)
            {
                await tx.RollbackAsync(ct);
                return Conflict(new { error = "The reservation status changed. Refresh and retry." });
            }

            ReleaseSeats(tracked, now);
            payment = new Payment
            {
                ReservationId = reservationId,
                Amount = amount,
                Currency = currency,
                Status = PaymentService.Failed,
                FailureReason = charge.FailureReason ?? "Gateway declined the charge",
                RecordedByUserId = userId,
                ReceivedAt = now
            };
            await RecordAttemptAsync(tracked, BookingFailureReason.PaymentFailed, now, ct);
        }

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Ok(new PaymentChargeResponse(
            reservationId,
            charge.Success ? ReservationStatus.Confirmed.ToString() : ReservationStatus.Expired.ToString(),
            charge.Success,
            charge.FailureReason,
            Project(payment)));
    }

    /// <summary>
    /// U10/D22 adapter callback: the gateway posts charge outcomes here with a shared
    /// secret. This is the derived local/webhook mechanism; a real provider's webhook
    /// details remain an open human decision (U10).
    /// </summary>
    [HttpPost("gateway/webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> GatewayWebhook(
        [FromBody] GatewayWebhookEvent request, CancellationToken ct)
    {
        var providedSecret = Request.Headers["X-Gateway-Secret"].ToString();
        if (string.IsNullOrEmpty(providedSecret)
            || !string.Equals(providedSecret, _gatewayOptions.WebhookSecret, StringComparison.Ordinal))
            return Unauthorized(new { error = "Invalid gateway secret." });

        var payment = await _db.Payments
            .FirstOrDefaultAsync(p => p.GatewayPaymentId == request.GatewayPaymentId, ct);
        if (payment is null) return Ok(new { status = "noop" });

        var reservation = await _db.Reservations
            .Include(r => r.Seats)
            .FirstOrDefaultAsync(r => r.Id == payment.ReservationId, ct);
        if (reservation is null || reservation.Status != ReservationStatus.Pending)
            return Ok(new { status = "noop" });

        var succeeded = string.Equals(request.EventType, "succeeded", StringComparison.OrdinalIgnoreCase);
        var failed = string.Equals(request.EventType, "failed", StringComparison.OrdinalIgnoreCase);
        if (!succeeded && !failed) return Ok(new { status = "ignored" });

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;
        if (succeeded)
        {
            var updated = await _db.Reservations
                .Where(r => r.Id == reservation.Id && r.Status == ReservationStatus.Pending && r.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Confirmed), ct);
            if (updated == 0)
            {
                await tx.RollbackAsync(ct);
                return Ok(new { status = "noop" });
            }
            payment.Status = PaymentService.Received;
        }
        else
        {
            var updated = await _db.Reservations
                .Where(r => r.Id == reservation.Id && r.Status == ReservationStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Expired), ct);
            if (updated == 0)
            {
                await tx.RollbackAsync(ct);
                return Ok(new { status = "noop" });
            }

            ReleaseSeats(reservation, now);
            payment.Status = PaymentService.Failed;
            payment.FailureReason = request.FailureReason;
            await RecordAttemptAsync(reservation, BookingFailureReason.PaymentFailed, now, ct);
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new { status = succeeded ? "confirmed" : "expired", paymentId = payment.Id });
    }

    /// <summary>
    /// Sprint 16: start a Stripe Checkout session (test mode) for a pending reservation.
    /// The amount is the price locked into the seats (C29/D21), never client-supplied.
    /// The reservation is only confirmed by the signed webhook, never by this call.
    /// </summary>
    [HttpPost("{reservationId:guid}/checkout")]
    public async Task<IActionResult> Checkout(Guid reservationId, CancellationToken ct)
    {
        if (!StripeEnabled)
            return BadRequest(new { error = "Stripe is not enabled. Use /payments/{id}/charge." });
        if (!_stripe.IsTestKey)
            return StatusCode(503, new { error = "Only Stripe test keys are allowed." });

        var userId = CurrentUserId;
        var isAdmin = User.IsInRole("Admin");
        var reservation = await _db.Reservations
            .AsNoTracking()
            .Include(r => r.Showtime).ThenInclude(s => s.Movie)
            .Include(r => r.Seats)
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == reservationId && (r.UserId == userId || isAdmin), ct);
        if (reservation is null) return NotFound(new { error = "Reservation not found." });

        var now = DateTime.UtcNow;
        if (reservation.Status == ReservationStatus.Confirmed)
            return Conflict(new { error = "Reservation is already confirmed." });
        if (reservation.Status == ReservationStatus.Expired
            || (reservation.Status == ReservationStatus.Pending
                && !PaymentService.HoldStillValid(reservation.ExpiresAt, now)))
        {
            await ExpireIfPendingAsync(reservationId, now, ct);
            return Conflict(new { error = "The 10-minute hold expired; seats were released." });
        }
        if (reservation.Status != ReservationStatus.Pending)
            return Conflict(new { error = $"Cannot pay a {reservation.Status} reservation." });

        var frontend = _stripeOptions.FrontendBaseUrl.TrimEnd('/');
        if (string.IsNullOrEmpty(frontend))
            return StatusCode(503, new { error = "Stripe:FrontendBaseUrl is not configured." });

        var amount = reservation.Seats.Sum(s => s.PriceLocked);
        var result = await _stripe.CreateCheckoutSessionAsync(
            new StripeCheckoutRequest(
                reservationId, amount, reservation.Showtime.Currency,
                $"{reservation.Showtime.Movie.Title} tickets ({reservation.Seats.Count} seat(s))",
                $"{frontend}/reservations?payment=success&reservation={reservationId}",
                $"{frontend}/reservations?payment=cancelled&reservation={reservationId}",
                reservation.User?.Email), ct);
        if (!result.Success || result.Url is null || result.SessionId is null)
            return StatusCode(502, new { error = "Could not start Stripe Checkout: " + result.Error });

        return Ok(new CheckoutSessionResponse(reservationId, result.SessionId, result.Url));
    }

    /// <summary>
    /// Sprint 16: Stripe webhook. The signature (Stripe-Signature, HMAC-SHA256 with the
    /// endpoint signing secret) is verified over the raw body before anything is read.
    /// checkout.session.completed with payment_status=paid confirms a still-valid hold;
    /// if the hold already expired, the payment is refunded instead. Replays are no-ops.
    /// </summary>
    [HttpPost("stripe/webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> StripeWebhook(CancellationToken ct)
    {
        if (!StripeEnabled || string.IsNullOrEmpty(_stripeOptions.WebhookSecret))
            return NotFound();

        string payload;
        using (var reader = new StreamReader(Request.Body))
            payload = await reader.ReadToEndAsync(ct);

        if (!StripeClient.VerifySignature(
                payload, Request.Headers["Stripe-Signature"].ToString(),
                _stripeOptions.WebhookSecret, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5)))
            return BadRequest(new { error = "Invalid Stripe signature." });

        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;
        var type = root.GetProperty("type").GetString();
        if (type != "checkout.session.completed" && type != "checkout.session.async_payment_succeeded")
            return Ok(new { status = "ignored" });

        var session = root.GetProperty("data").GetProperty("object");
        if (!string.Equals(session.GetProperty("payment_status").GetString(), "paid", StringComparison.Ordinal))
            return Ok(new { status = "ignored" });

        var intentId = session.TryGetProperty("payment_intent", out var pi) ? pi.GetString() : null;
        var reservationRef = session.TryGetProperty("client_reference_id", out var cr) ? cr.GetString() : null;
        if (string.IsNullOrEmpty(intentId) || !Guid.TryParse(reservationRef, out var reservationId))
            return Ok(new { status = "ignored" });

        if (root.TryGetProperty("livemode", out var live) && live.GetBoolean())
            return BadRequest(new { error = "Live events are not allowed." });

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        // Serialize all webhook deliveries for this reservation before checking the receipt.
        var locked = await _db.Reservations
            .FromSqlInterpolated($"SELECT * FROM Reservations WITH (UPDLOCK, HOLDLOCK) WHERE Id = {reservationId}")
            .AsNoTracking().FirstOrDefaultAsync(ct);
        if (locked is null) return Ok(new { status = "noop" });

        if (await _db.Payments.AnyAsync(p => p.GatewayPaymentId == intentId, ct))
            return Ok(new { status = "duplicate" });

        var reservation = await _db.Reservations
            .Include(r => r.Seats)
            .Include(r => r.Showtime)
            .FirstOrDefaultAsync(r => r.Id == reservationId, ct);
        if (reservation is null) return Ok(new { status = "noop" });

        var paidAmount = session.TryGetProperty("amount_total", out var at) && at.TryGetInt64(out var minor)
            ? minor / 100m
            : reservation.Seats.Sum(s => s.PriceLocked);
        var currency = (session.TryGetProperty("currency", out var cur) ? cur.GetString() : null)
            ?.ToUpperInvariant() ?? reservation.Showtime.Currency;

        if (paidAmount != reservation.Seats.Sum(s => s.PriceLocked)
            || currency != reservation.Showtime.Currency.ToUpperInvariant())
            return BadRequest(new { error = "Payment amount or currency does not match the reservation." });
        var now = DateTime.UtcNow;
        var updated = await _db.Reservations
            .Where(r => r.Id == reservationId && r.Status == ReservationStatus.Pending && r.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Confirmed), ct);

        if (updated == 0)
        {
            // Paid after the hold lapsed (or reservation no longer pending): give the money back.
            var refund = await _stripe.RefundAsync(intentId, ct);
            if (!refund.Success)
                return StatusCode(500, new { error = "Automatic test refund failed; retry delivery." });
            _db.Payments.Add(new Payment
            {
                ReservationId = reservationId,
                Amount = paidAmount,
                Currency = currency,
                Status = PaymentService.Failed,
                ReceiptNumber = Truncate(intentId, 100),
                GatewayPaymentId = intentId,
                FailureReason = Truncate(refund.Success
                    ? "Paid after the hold expired; refunded automatically."
                    : "Paid after the hold expired; automatic refund failed: " + refund.FailureReason, 500),
                IsRefunded = refund.Success,
                RefundedAmount = refund.Success ? paidAmount : null,
                RefundedAt = refund.Success ? now : null,
                RefundReason = refund.Success ? "Hold expired before payment completed." : null,
                ReceivedAt = now
            });
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Ok(new { status = "refunded" });
        }

        _db.Payments.Add(new Payment
        {
            ReservationId = reservationId,
            Amount = paidAmount,
            Currency = currency,
            Status = PaymentService.Received,
            ReceiptNumber = Truncate(intentId, 100),
            Note = "Stripe Checkout (test mode)",
            GatewayPaymentId = intentId,
            ReceivedAt = now
        });
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new { status = "confirmed" });
    }

    /// <summary>U8/D23: an admin opens a dispute on a received, non-refunded payment.</summary>
    [HttpPost("{paymentId:guid}/dispute")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Dispute(
        Guid paymentId, [FromBody] PaymentDisputeRequest request, CancellationToken ct)
    {
        var reason = request.Reason?.Trim();
        if (string.IsNullOrEmpty(reason))
            return BadRequest(new { error = "Dispute reason is required." });
        if (reason.Length > 500)
            return BadRequest(new { error = "Dispute reason cannot exceed 500 characters." });

        var payment = await _db.Payments.FirstOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null) return NotFound(new { error = "Payment not found." });
        if (payment.Status != PaymentService.Received
            || payment.DisputeStatus is not null
            || payment.IsRefunded)
            return Conflict(new { error = "Only a received, non-refunded payment without a dispute can be disputed." });

        payment.DisputeStatus = PaymentService.DisputeOpened;
        payment.DisputeReason = reason;
        payment.DisputedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(Project(payment));
    }

    /// <summary>
    /// U8/D23: an admin resolves a dispute. A full refund follows D16 fields; the
    /// adapter refund call is recorded, with no external money movement in this mechanism.
    /// </summary>
    [HttpPost("{paymentId:guid}/resolve-dispute")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ResolveDispute(
        Guid paymentId, [FromBody] PaymentResolveRequest request, CancellationToken ct)
    {
        var payment = await _db.Payments.FirstOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null) return NotFound(new { error = "Payment not found." });
        if (payment.DisputeStatus != PaymentService.DisputeOpened)
            return Conflict(new { error = "Only an opened dispute can be resolved." });

        var now = DateTime.UtcNow;
        if (request.Refund && !payment.IsRefunded)
        {
            var refund = await _gateway.RefundAsync(
                new PaymentGatewayRefundRequest(
                    payment.GatewayPaymentId ?? string.Empty, payment.Amount, payment.Currency), ct);
            if (!refund.Success)
            {
                var detail = "Gateway refund failed: " + (refund.FailureReason ?? "unknown error");
                payment.Note = Truncate(
                    string.IsNullOrWhiteSpace(payment.Note) ? detail : payment.Note + "; " + detail, 500);
                await _db.SaveChangesAsync(ct);
                return StatusCode(502, new { error = "Refund failed. Payment was not marked refunded." });
            }

            payment.IsRefunded = true;
            payment.RefundedAmount = payment.Amount;
            payment.RefundedAt = now;
            payment.RefundReason = Truncate(
                "Dispute resolved — full refund."
                + (string.IsNullOrWhiteSpace(request.Note) ? "" : " " + request.Note.Trim()), 500);
        }

        payment.DisputeStatus = PaymentService.DisputeResolved;
        payment.ResolvedAt = now;
        await _db.SaveChangesAsync(ct);
        return Ok(Project(payment));
    }

    /// <summary>U8/D23: admin list of disputed payments (newest dispute first).</summary>
    [HttpGet("disputes")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Disputes(CancellationToken ct)
    {
        var disputes = await _db.Payments
            .Where(p => p.DisputeStatus != null)
            .OrderByDescending(p => p.DisputedAt)
            .Select(p => new PaymentDisputeItem(
                p.Id, p.ReservationId, p.Reservation.User.Username,
                p.Reservation.Showtime.Movie.Title,
                p.Amount, p.Currency, p.Status,
                p.DisputeStatus, p.DisputeReason, p.DisputedAt, p.ResolvedAt,
                p.IsRefunded, p.GatewayPaymentId))
            .ToListAsync(ct);
        return Ok(disputes);
    }

    /// <summary>Used when a receive request arrives just after the hold expired.</summary>
    private async Task ExpireIfPendingAsync(Guid reservationId, DateTime now, CancellationToken ct)
    {
        var affected = await _db.Reservations
            .Where(r => r.Id == reservationId && r.Status == ReservationStatus.Pending && r.ExpiresAt <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Expired), ct);
        if (affected == 0) return;

        var reservation = await _db.Reservations
            .Include(r => r.Seats)
            .FirstAsync(r => r.Id == reservationId, ct);
        ReleaseSeats(reservation, now);
        if (!await _db.BookingAttempts.AnyAsync(
                ba => ba.ReservationId == reservationId && ba.Reason == BookingFailureReason.PendingExpired, ct))
            await RecordAttemptAsync(reservation, BookingFailureReason.PendingExpired, now, ct);

        await _db.SaveChangesAsync(ct);
    }

    private static void ReleaseSeats(Reservation reservation, DateTime now)
    {
        foreach (var seat in reservation.Seats.Where(s => s.ReleasedAt is null))
            seat.ReleasedAt = now;
    }

    private async Task RecordAttemptAsync(
        Reservation reservation, BookingFailureReason reason, DateTime now, CancellationToken ct)
    {
        var seatIds = reservation.Seats.Select(s => s.SeatId).ToList();
        var labels = await _db.Seats.Where(s => seatIds.Contains(s.Id)).Select(s => s.Label).ToListAsync(ct);
        _db.BookingAttempts.Add(new BookingAttempt
        {
            UserId = reservation.UserId,
            ShowtimeId = reservation.ShowtimeId,
            ReservationId = reservation.Id,
            Reason = reason,
            SeatLabels = string.Join(", ", labels),
            AttemptedAt = now
        });
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static PaymentResponse Project(Payment p) => new(
        p.Id, p.ReservationId, p.Amount, p.Currency, p.Status,
        p.ReceiptNumber, p.FailureReason, p.ReceivedAt,
        p.IsRefunded, p.RefundedAmount, p.RefundedAt,
        p.DisputeStatus, p.DisputeReason, p.DisputedAt, p.ResolvedAt,
        p.GatewayPaymentId, p.RefundReason);
}
