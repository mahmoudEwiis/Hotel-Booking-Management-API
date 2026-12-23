using HotelBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments", table => table.HasCheckConstraint("CK_Payments_Amount", "[Amount] >= 0"));
        builder.Property(p => p.Amount).HasPrecision(18, 2);

        // The database's own guard for the rule in Booking: one pending or paid payment per booking.
        builder.HasIndex(p => p.BookingId, "UX_Payments_BookingId_Active")
            .IsUnique()
            .HasFilter("[StatusId] IN (1, 2)");
        builder.HasIndex(p => p.BookingId);

        builder.HasOne(p => p.Booking).WithMany(b => b.Payments).HasForeignKey(p => p.BookingId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PaymentMethodLookup>().WithMany().HasForeignKey(p => p.PaymentMethodId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PaymentStatusLookup>().WithMany().HasForeignKey(p => p.StatusId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
