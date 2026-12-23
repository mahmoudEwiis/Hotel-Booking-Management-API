using HotelBooking.Application.Bookings;
using HotelBooking.Application.Common;
using HotelBooking.Domain.Common;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HotelBooking.Infrastructure.Persistence;

public static class DemoDataSeeder
{
    private const string HotelName = "Demo Hotel";

    /// <summary>
    /// Creates a customer with a completed stay, so reviews can be tried without waiting for a stay to end.
    /// Needs SeedDemo:Email and SeedDemo:Password. For development only.
    /// </summary>
    public static async Task SeedDemoDataAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var email = configuration["SeedDemo:Email"];
        var password = configuration["SeedDemo:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (!await db.Users.AnyAsync(u => u.Email == email))
        {
            await scope.ServiceProvider.GetRequiredService<UserCreator>().CreateAsync(
                "Demo Customer", email, phoneNumber: null, password, Roles.Customer, CancellationToken.None);
        }
        var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        if (await db.Bookings.AnyAsync(b => b.UserId == userId))
        {
            return;
        }

        var room = await db.Rooms.FirstOrDefaultAsync(r => r.Hotel.Name == HotelName)
            ?? await CreateRoomAsync(db);
        if (room is null)
        {
            return;
        }

        var clock = scope.ServiceProvider.GetRequiredService<BusinessClock>();
        var stay = new StayPeriod(clock.Today.AddDays(-10), clock.Today.AddDays(-7));
        var bookedAt = clock.Now.AddDays(-15);
        var booking = Booking.Create(
            room, userId, stay, guests: 2, stay.CheckIn.AddDays(-5), bookedAt, clock.HoldTime);
        var payment = booking.AddPayment(PaymentMethod.Card, bookedAt);
        booking.SettlePayment(payment.Id, paid: true, bookedAt, clock.HoldTime);
        booking.Confirm(bookedAt);
        booking.Complete(clock.Today);
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
    }

    // Null when an admin has removed all the lookups that a hotel and a room need.
    private static async Task<Room?> CreateRoomAsync(ApplicationDbContext db)
    {
        var city = await db.Set<City>().OrderBy(c => c.Id).FirstOrDefaultAsync();
        var category = await db.Set<HotelCategory>().OrderBy(c => c.Id).FirstOrDefaultAsync();
        var roomType = await db.Set<RoomType>().OrderBy(t => t.Id).FirstOrDefaultAsync();
        if (city is null || category is null || roomType is null)
        {
            return null;
        }

        var hotel = new Hotel
        {
            Name = HotelName,
            Address = "1 Demo Street",
            CityId = city.Id,
            CategoryId = category.Id
        };
        var room = new Room { RoomNumber = "101", RoomTypeId = roomType.Id, Capacity = 2, PricePerNight = 1000 };
        hotel.Rooms.Add(room);
        db.Hotels.Add(hotel);
        await db.SaveChangesAsync();
        return room;
    }
}
