namespace MovieReservationSystem.Api.Services;

public class JwtOptions
{
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "MovieReservationSystem";
    public string Audience { get; set; } = "MovieReservationSystem";
    public int ExpiryMinutes { get; set; } = 60;
}