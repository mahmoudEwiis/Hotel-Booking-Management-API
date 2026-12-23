using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Common;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Infrastructure.Persistence;

/// <summary>The only place that defines "overlaps" and "matches", shared by booking, availability and search.</summary>
internal static class BookingQueryExtensions
{
    /// <summary>
    /// Bookings that hold their room on any night of the stay. A booking that ends on the day the stay begins
    /// doesn't overlap.
    /// </summary>
    public static IQueryable<Booking> HoldingDuring(
        this IQueryable<Booking> bookings, StayPeriod stay, DateTimeOffset now)
    {
        var (checkIn, checkOut) = stay;
        return bookings
            .Where(Booking.HoldsRoom(now))
            .Where(b => b.CheckIn < checkOut && b.CheckOut > checkIn);
    }

    public static IQueryable<Room> AvailableFor(
        this IQueryable<Room> rooms, ApplicationDbContext db, StayPeriod? stay, DateTimeOffset now)
    {
        if (stay is null)
        {
            return rooms;
        }
        var holding = db.Bookings.HoldingDuring(stay.Value, now);
        return rooms.Where(r => !holding.Any(b => b.RoomId == r.Id));
    }

    public static IQueryable<Room> Matching(this IQueryable<Room> rooms, RoomCriteria criteria)
    {
        if (criteria.RoomTypeId is { } roomTypeId)
        {
            rooms = rooms.Where(r => r.RoomTypeId == roomTypeId);
        }
        return rooms.Matching(criteria.Guests, criteria.MinPrice, criteria.MaxPrice);
    }

    public static IQueryable<Room> Matching(
        this IQueryable<Room> rooms, int? guests, decimal? minPrice, decimal? maxPrice)
    {
        if (guests is not null)
        {
            rooms = rooms.Where(r => r.Capacity >= guests);
        }
        if (minPrice is not null)
        {
            rooms = rooms.Where(r => r.PricePerNight >= minPrice);
        }
        if (maxPrice is not null)
        {
            rooms = rooms.Where(r => r.PricePerNight <= maxPrice);
        }
        return rooms;
    }
}
