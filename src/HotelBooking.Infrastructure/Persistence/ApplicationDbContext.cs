using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Domain.Entities;
using HotelBooking.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Persistence;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<int>, int>(options), IUnitOfWork
{
    private const int ForeignKeyViolation = 547;
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Hotel> Hotels => Set<Hotel>();
    public DbSet<Room> Rooms => Set<Room>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException ex) when (ToConflictMessage(ex) is { } message)
        {
            throw new ConflictException(message, ex);
        }
    }

    private static string? ToConflictMessage(DbUpdateException exception) =>
        (exception.InnerException as SqlException)?.Number switch
        {
            UniqueIndexViolation or UniqueConstraintViolation =>
                "A record with the same unique values already exists",
            // Error 547 also covers CHECK constraints; those are bugs, not conflicts.
            ForeignKeyViolation when exception.InnerException.Message.Contains("REFERENCE") =>
                "The record is still in use",
            _ => null
        };
}
