using System.Text.RegularExpressions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

internal sealed partial class LookupConfiguration :
    IEntityTypeConfiguration<City>,
    IEntityTypeConfiguration<HotelCategory>,
    IEntityTypeConfiguration<RoomType>,
    IEntityTypeConfiguration<Amenity>,
    IEntityTypeConfiguration<BookingStatusLookup>,
    IEntityTypeConfiguration<PaymentMethodLookup>,
    IEntityTypeConfiguration<PaymentStatusLookup>
{
    public void Configure(EntityTypeBuilder<City> builder)
    {
        ConfigureLookup(builder, "Cities");
        builder.HasData(
            new City { Id = 1, Name = "Cairo" },
            new City { Id = 2, Name = "Giza" },
            new City { Id = 3, Name = "Alexandria" });
    }

    public void Configure(EntityTypeBuilder<HotelCategory> builder)
    {
        ConfigureLookup(builder, "HotelCategories");
        builder.HasData(
            new HotelCategory { Id = 1, Name = "3 Stars" },
            new HotelCategory { Id = 2, Name = "4 Stars" },
            new HotelCategory { Id = 3, Name = "5 Stars" });
    }

    public void Configure(EntityTypeBuilder<RoomType> builder)
    {
        ConfigureLookup(builder, "RoomTypes");
        builder.HasData(
            new RoomType { Id = 1, Name = "Single" },
            new RoomType { Id = 2, Name = "Double" },
            new RoomType { Id = 3, Name = "Triple" },
            new RoomType { Id = 4, Name = "Suite" });
    }

    public void Configure(EntityTypeBuilder<Amenity> builder)
    {
        ConfigureLookup(builder, "Amenities");
        builder.HasData(
            new Amenity { Id = 1, Name = "WiFi" },
            new Amenity { Id = 2, Name = "Pool" },
            new Amenity { Id = 3, Name = "Parking" },
            new Amenity { Id = 4, Name = "Gym" });
    }

    public void Configure(EntityTypeBuilder<BookingStatusLookup> builder) =>
        ConfigureEnumLookup<BookingStatusLookup, BookingStatus>(
            builder, "BookingStatuses", (id, name) => new BookingStatusLookup { Id = id, Name = name });

    public void Configure(EntityTypeBuilder<PaymentMethodLookup> builder) =>
        ConfigureEnumLookup<PaymentMethodLookup, PaymentMethod>(
            builder, "PaymentMethods", (id, name) => new PaymentMethodLookup { Id = id, Name = name });

    public void Configure(EntityTypeBuilder<PaymentStatusLookup> builder) =>
        ConfigureEnumLookup<PaymentStatusLookup, PaymentStatus>(
            builder, "PaymentStatuses", (id, name) => new PaymentStatusLookup { Id = id, Name = name });

    private static void ConfigureLookup<T>(EntityTypeBuilder<T> builder, string table) where T : LookupEntity
    {
        builder.ToTable(table);
        builder.Property(l => l.Name).HasMaxLength(100);
        builder.HasIndex(l => l.Name).IsUnique();
    }

    private static void ConfigureEnumLookup<T, TEnum>(
        EntityTypeBuilder<T> builder, string table, Func<int, string, T> create)
        where T : LookupEntity
        where TEnum : struct, Enum
    {
        ConfigureLookup(builder, table);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.HasData(Enum.GetValues<TEnum>().Select(value =>
            create(Convert.ToInt32(value), WordStart().Replace(value.ToString(), " "))));
    }

    /// <summary>Finds the word breaks in an enum name, so BankTransfer is stored as "Bank Transfer".</summary>
    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex WordStart();
}
