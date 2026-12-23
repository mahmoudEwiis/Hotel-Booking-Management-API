namespace HotelBooking.Application.Auth;

public interface IAuthService
{
    Task<UserProfile> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);
    Task<AuthTokens> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    /// <summary>Exchanges a refresh token for a new pair. Each refresh token works once.</summary>
    Task<AuthTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    Task LogoutAsync(int userId, string refreshToken, CancellationToken cancellationToken);
    Task<UserProfile> GetProfileAsync(int userId);
    Task<UserProfile> UpdateProfileAsync(int userId, UpdateProfileRequest request);
}
