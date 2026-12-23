using HotelBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

internal sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("Rooms", table =>
        {
            table.HasCheckConstraint("CK_Rooms_Capacity", "[Capacity] > 0");
            table.HasCheckConstraint("CK_Rooms_PricePerNight", "[PricePerNight] > 0");
        });
        builder.Property(r => r.RoomNumber).HasMaxLength(20);
        builder.Property(r => r.Description).HasMaxLength(2000);
        builder.Property(r => r.PricePerNight).HasPrecision(18, 2);
        builder.HasIndex(r => new { r.HotelId, r.RoomNumber }).IsUnique();

        builder.HasOne(r => r.Hotel).WithMany(h => h.Rooms).HasForeignKey(r => r.HotelId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.RoomType).WithMany().HasForeignKey(r => r.RoomTypeId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Amenities).WithMany().UsingEntity(
            "RoomAmenities",
            right => right.HasOne(typeof(Amenity)).WithMany().HasForeignKey("AmenityId")
                .OnDelete(DeleteBehavior.Restrict),
            left => left.HasOne(typeof(Room)).WithMany().HasForeignKey("RoomId")
                .OnDelete(DeleteBehavior.Cascade),
            join => join.HasKey("RoomId", "AmenityId"));
    }
}
