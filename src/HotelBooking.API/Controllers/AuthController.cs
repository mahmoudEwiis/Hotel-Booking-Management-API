using HotelBooking.API.Common;
using HotelBooking.Application.Auth;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HotelBooking.API.Controllers;

public class AuthController(IAuthService authService, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Create a customer account.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [HttpPost("register")]
    [ProducesResponseType<ApiResponse<UserProfile>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var profile = await authService.RegisterAsync(request, cancellationToken);
        return CreatedResponse(nameof(GetProfile), new { }, profile, "Account created successfully");
    }

    /// <summary>Sign in and get an access token and a refresh token.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [HttpPost("login")]
    [ProducesResponseType<ApiResponse<AuthTokens>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken) =>
        Success(await authService.LoginAsync(request, cancellationToken), "Logged in successfully");

    /// <summary>Exchange a refresh token for a new pair of tokens.</summary>
    /// <remarks>Each refresh token works once. Reusing an old one ends all of the user's sessions.</remarks>
    [AllowAnonymous]
    [HttpPost("refresh-token")]
    [ProducesResponseType<ApiResponse<AuthTokens>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken(RefreshTokenRequest request, CancellationToken cancellationToken) =>
        Success(await authService.RefreshAsync(request.RefreshToken, cancellationToken), "Token refreshed successfully");

    /// <summary>Revoke a refresh token.</summary>
    /// <remarks>The current access token stays valid until it expires.</remarks>
    [HttpPost("logout")]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(currentUser.Id, request.RefreshToken, cancellationToken);
        return Success<object?>(null, "Logged out successfully");
    }

    /// <summary>Get the signed-in user's profile.</summary>
    [HttpGet("profile")]
    [ProducesResponseType<ApiResponse<UserProfile>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetProfile() =>
        Success(await authService.GetProfileAsync(currentUser.Id), "Profile retrieved successfully");

    /// <summary>Update the signed-in user's name and phone number.</summary>
    [HttpPut("profile")]
    [ProducesResponseType<ApiResponse<UserProfile>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest request) =>
        Success(await authService.UpdateProfileAsync(currentUser.Id, request), "Profile updated successfully");
}
