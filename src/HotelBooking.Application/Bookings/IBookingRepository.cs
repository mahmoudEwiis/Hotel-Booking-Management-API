using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Common;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Bookings;

public interface IBookingRepository
{
    Task<PagedResult<BookingDto>> ListAsync(BookingListRequest request, CancellationToken cancellationToken);
    Task<BookingDto?> GetDetailsAsync(int id, CancellationToken cancellationToken);
    Task<int?> GetRoomIdAsync(int id, CancellationToken cancellationToken);
    Task<Booking?> FindAsync(int id, CancellationToken cancellationToken);

    /// <summary>Whether another booking holds the room on any of these nights. Only reliable under the room's lock.</summary>
    Task<bool> HasOverlapAsync(
        int roomId, StayPeriod stay, DateTimeOffset now, int? exceptBookingId, CancellationToken cancellationToken);

    Task<bool> RoomHasUpcomingAsync(
        int roomId, DateOnly today, DateTimeOffset now, CancellationToken cancellationToken);

    Task<bool> HotelHasUpcomingAsync(
        int hotelId, DateOnly today, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Booking booking);
}
