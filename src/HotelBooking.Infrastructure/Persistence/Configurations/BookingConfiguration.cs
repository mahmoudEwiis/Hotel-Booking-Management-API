using HotelBooking.Domain.Entities;
using HotelBooking.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings", table =>
        {
            table.HasCheckConstraint("CK_Bookings_Dates", "[CheckOut] > [CheckIn]");
            table.HasCheckConstraint("CK_Bookings_NumberOfGuests", "[NumberOfGuests] > 0");
        });
        builder.Ignore(b => b.ActivePayment);
        builder.Property(b => b.PricePerNight).HasPrecision(18, 2);
        builder.Property(b => b.TotalAmount).HasPrecision(18, 2);

        // Covers the overlap check, so it reads only the rows of one room.
        builder.HasIndex(b => new { b.RoomId, b.CheckIn, b.CheckOut })
            .IncludeProperties(b => new { b.StatusId, b.ExpiresAt });

        // Restrict everywhere: booking history is never deleted.
        builder.HasOne(b => b.Room).WithMany().HasForeignKey(b => b.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BookingStatusLookup>().WithMany().HasForeignKey(b => b.StatusId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
