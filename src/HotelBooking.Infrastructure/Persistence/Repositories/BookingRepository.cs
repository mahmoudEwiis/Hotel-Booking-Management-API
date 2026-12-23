using HotelBooking.Application.Bookings;
using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Common;
using HotelBooking.Domain.Entities;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Persistence.Repositories;

public sealed class BookingRepository(ApplicationDbContext db) : IBookingRepository
{
    public Task<PagedResult<BookingDto>> ListAsync(BookingListRequest request, CancellationToken cancellationToken)
    {
        IQueryable<Booking> query = db.Bookings;

        if (request.UserId is { } userId)
        {
            query = query.Where(b => b.UserId == userId);
        }
        if (request.HotelId is { } hotelId)
        {
            query = query.Where(b => b.Room.HotelId == hotelId);
        }
        if (request.RoomId is { } roomId)
        {
            query = query.Where(b => b.RoomId == roomId);
        }
        if (request.Status is { } status)
        {
            query = query.Where(b => b.StatusId == (int)status);
        }

        return query
            .OrderByDescending(b => b.Id)
            .ProjectToType<BookingDto>()
            .ToPagedResultAsync(request, cancellationToken);
    }

    public Task<BookingDto?> GetDetailsAsync(int id, CancellationToken cancellationToken) =>
        db.Bookings.Where(b => b.Id == id).ProjectToType<BookingDto>().SingleOrDefaultAsync(cancellationToken);

    public Task<int?> GetRoomIdAsync(int id, CancellationToken cancellationToken) =>
        db.Bookings.Where(b => b.Id == id).Select(b => (int?)b.RoomId).SingleOrDefaultAsync(cancellationToken);

    public Task<Booking?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Bookings.Include(b => b.Payments).SingleOrDefaultAsync(b => b.Id == id, cancellationToken);

    public Task<bool> HasOverlapAsync(
        int roomId, StayPeriod stay, DateTimeOffset now, int? exceptBookingId, CancellationToken cancellationToken) =>
        db.Bookings
            .Where(b => b.RoomId == roomId && (exceptBookingId == null || b.Id != exceptBookingId))
            .HoldingDuring(stay, now)
            .AnyAsync(cancellationToken);

    public Task<bool> RoomHasUpcomingAsync(
        int roomId, DateOnly today, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Bookings
            .Where(Booking.HoldsRoom(now))
            .AnyAsync(b => b.RoomId == roomId && b.CheckOut > today, cancellationToken);

    public Task<bool> HotelHasUpcomingAsync(
        int hotelId, DateOnly today, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Bookings
            .Where(Booking.HoldsRoom(now))
            .AnyAsync(b => b.Room.HotelId == hotelId && b.CheckOut > today, cancellationToken);

    public void Add(Booking booking) => db.Bookings.Add(booking);
}
