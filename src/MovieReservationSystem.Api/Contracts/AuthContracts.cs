namespace MovieReservationSystem.Api.Contracts;

public record SignupRequest(string Username, string Email, string Password);

public record LoginRequest(string UsernameOrEmail, string Password);