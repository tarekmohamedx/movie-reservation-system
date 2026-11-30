namespace MovieReservationSystem.Api.Configuration;

/// <summary>U10/D22 adapter settings; the real provider choice is still a human decision.</summary>
public class PaymentGatewayOptions
{
    public string Provider { get; set; } = "Sandbox";
    public string WebhookSecret { get; set; } = string.Empty;
    public string ForceDeclinePrefix { get; set; } = "fail";
}

/// <summary>Sprint 16: Stripe test-mode settings (PaymentGateway:Provider = "Stripe").</summary>
public class StripeOptions
{
    public string SecretKey { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;
    /// <summary>Public frontend origin used for the Checkout success/cancel redirects.</summary>
    public string FrontendBaseUrl { get; set; } = string.Empty;
}
