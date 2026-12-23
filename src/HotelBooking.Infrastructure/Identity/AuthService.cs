using HotelBooking.Application.Auth;
using HotelBooking.Application.Common;
using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Identity;

public sealed class AuthService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    UserCreator userCreator,
    TokenGenerator tokens,
    TimeProvider clock) : IAuthService
{
    public async Task<UserProfile> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var user = await userCreator.CreateAsync(
            request.FullName, request.Email, request.PhoneNumber, request.Password, Roles.Customer,
            cancellationToken);
        return await ToProfileAsync(user);
    }

    public async Task<AuthTokens> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            // Spend the same time as a real check, so response time doesn't reveal which emails exist.
            userManager.PasswordHasher.HashPassword(new ApplicationUser { FullName = "" }, request.Password);
            throw InvalidCredentials();
        }

        var passwordIsCorrect = await userManager.CheckPasswordAsync(user, request.Password);

        if (!user.IsActive || await userManager.IsLockedOutAsync(user))
        {
            throw InvalidCredentials();
        }

        if (!passwordIsCorrect)
        {
            await userManager.AccessFailedAsync(user);
            throw InvalidCredentials();
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var now = clock.GetUtcNow();
        await db.RefreshTokens
            .Where(t => t.UserId == user.Id && t.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

        return await IssueTokensAsync(user, now, cancellationToken);
    }

    public async Task<AuthTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var hash = TokenGenerator.Hash(refreshToken);
        var newTokens = await db.Database.CreateExecutionStrategy()
            .ExecuteAsync(ct => TryRotateAsync(hash, ct), cancellationToken);

        if (newTokens is not null)
        {
            return newTokens;
        }

        // A token that was already used or revoked may have been stolen, so end every session of its owner.
        var ownerId = await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.RevokedAt != null)
            .Select(t => (int?)t.UserId)
            .SingleOrDefaultAsync(cancellationToken);

        if (ownerId is not null)
        {
            await RevokeAsync(db.RefreshTokens.Where(t => t.UserId == ownerId), cancellationToken);
        }

        throw new UnauthorizedException("Invalid refresh token");
    }

    public Task LogoutAsync(int userId, string refreshToken, CancellationToken cancellationToken)
    {
        var hash = TokenGenerator.Hash(refreshToken);
        return RevokeAsync(db.RefreshTokens.Where(t => t.TokenHash == hash && t.UserId == userId), cancellationToken);
    }

    public async Task<UserProfile> GetProfileAsync(int userId) => await ToProfileAsync(await GetUserAsync(userId));

    public async Task<UserProfile> UpdateProfileAsync(int userId, UpdateProfileRequest request)
    {
        var user = await GetUserAsync(userId);
        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.PhoneNumber;

        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new ConflictException("The profile was changed by another request. Please try again");
        }

        return await ToProfileAsync(user);
    }

    /// <summary>
    /// Revokes the token and issues its replacement in one transaction. Of several concurrent requests with
    /// the same token, the update matches a row for only one; the others wait for it and then get null.
    /// </summary>
    private async Task<AuthTokens?> TryRotateAsync(string hash, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var now = clock.GetUtcNow();
        var revoked = await RevokeAsync(
            db.RefreshTokens.Where(t => t.TokenHash == hash && t.ExpiresAt > now), cancellationToken);
        if (revoked == 0)
        {
            return null;
        }

        var user = await db.Users.SingleAsync(
            u => db.RefreshTokens.Any(t => t.TokenHash == hash && t.UserId == u.Id), cancellationToken);
        if (!user.IsActive)
        {
            return null;
        }

        var newTokens = await IssueTokensAsync(user, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return newTokens;
    }

    private Task<int> RevokeAsync(IQueryable<RefreshToken> query, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return query
            .Where(t => t.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }

    private async Task<AuthTokens> IssueTokensAsync(
        ApplicationUser user, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var roles = await userManager.GetRolesAsync(user);
        var (accessToken, accessExpiresAt) = tokens.CreateAccessToken(user.Id, roles, now);
        var (refreshToken, refreshExpiresAt) = tokens.CreateRefreshToken(now);

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = TokenGenerator.Hash(refreshToken),
            CreatedAt = now,
            ExpiresAt = refreshExpiresAt
        });
        await db.SaveChangesAsync(cancellationToken);

        return new AuthTokens(accessToken, accessExpiresAt, refreshToken, refreshExpiresAt);
    }

    private async Task<ApplicationUser> GetUserAsync(int userId) =>
        await userManager.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User not found");

    private async Task<UserProfile> ToProfileAsync(ApplicationUser user) =>
        new(user.Id, user.FullName, user.Email!, user.PhoneNumber, [.. await userManager.GetRolesAsync(user)]);

    private static UnauthorizedException InvalidCredentials() => new("Invalid email or password");
}
