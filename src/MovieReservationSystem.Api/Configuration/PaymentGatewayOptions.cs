namespace MovieReservationSystem.Api.Configuration;

/// <summary>U10/D22 adapter settings; the real provider choice is still a human decision.</summary>
public class PaymentGatewayOptions
{
    public string Provider { get; set; } = "Sandbox";
    public string WebhookSecret { get; set; } = string.Empty;
    public string ForceDeclinePrefix { get; set; } = "fail";
}
