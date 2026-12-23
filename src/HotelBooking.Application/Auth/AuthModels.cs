namespace HotelBooking.Application.Auth;

public sealed record RegisterRequest(string FullName, string Email, string Password, string? PhoneNumber);

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record UpdateProfileRequest(string FullName, string? PhoneNumber);

public sealed record AuthTokens(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

public sealed record UserProfile(
    int Id, string FullName, string Email, string? PhoneNumber, IReadOnlyList<string> Roles);
