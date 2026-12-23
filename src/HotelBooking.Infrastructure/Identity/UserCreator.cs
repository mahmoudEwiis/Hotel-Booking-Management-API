using FluentValidation;
using FluentValidation.Results;
using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Identity;

public sealed class UserCreator(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
{
    /// <summary>Creates the user and assigns the role together, so no user is ever left without a role.</summary>
    public Task<ApplicationUser> CreateAsync(
        string fullName, string email, string? phoneNumber, string password, string role,
        CancellationToken cancellationToken) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            var user = new ApplicationUser
            {
                FullName = fullName.Trim(),
                UserName = email,
                Email = email,
                PhoneNumber = phoneNumber
            };
            ThrowIfFailed(await userManager.CreateAsync(user, password));
            ThrowIfFailed(await userManager.AddToRoleAsync(user, role));

            await transaction.CommitAsync(ct);
            return user;
        }, cancellationToken);

    private static void ThrowIfFailed(IdentityResult result)
    {
        if (result.Succeeded)
        {
            return;
        }

        if (result.Errors.Any(e => e.Code is
            nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            throw new ConflictException("Email is already registered");
        }

        throw new ValidationException(result.Errors.Select(e => new ValidationFailure(
            e.Code.StartsWith("Password", StringComparison.Ordinal) ? "Password" : "Email", e.Description)));
    }
}
