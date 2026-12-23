using HotelBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

internal sealed class HotelConfiguration : IEntityTypeConfiguration<Hotel>
{
    public void Configure(EntityTypeBuilder<Hotel> builder)
    {
        builder.ToTable("Hotels");
        builder.Property(h => h.Name).HasMaxLength(150);
        builder.Property(h => h.Description).HasMaxLength(2000);
        builder.Property(h => h.Address).HasMaxLength(300);
        builder.HasIndex(h => new { h.CityId, h.Name }).IsUnique();

        // Restrict: a lookup that is in use can't be deleted.
        builder.HasOne(h => h.City).WithMany().HasForeignKey(h => h.CityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(h => h.Category).WithMany().HasForeignKey(h => h.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(h => h.Amenities).WithMany().UsingEntity(
            "HotelAmenities",
            right => right.HasOne(typeof(Amenity)).WithMany().HasForeignKey("AmenityId")
                .OnDelete(DeleteBehavior.Restrict),
            left => left.HasOne(typeof(Hotel)).WithMany().HasForeignKey("HotelId")
                .OnDelete(DeleteBehavior.Cascade),
            join => join.HasKey("HotelId", "AmenityId"));
    }
}
