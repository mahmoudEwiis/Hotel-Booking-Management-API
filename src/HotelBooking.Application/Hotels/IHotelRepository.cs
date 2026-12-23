using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Common;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Hotels;

public interface IHotelRepository
{
    Task<PagedResult<HotelSummary>> ListAsync(
        HotelListRequest request, bool includeInactive, CancellationToken cancellationToken);

    Task<HotelDetails?> GetDetailsAsync(int id, bool includeInactive, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(int id, bool includeInactive, CancellationToken cancellationToken);

    Task<PagedResult<HotelSearchResult>> SearchAsync(
        HotelSearchRequest request, StayPeriod? stay, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Loads the hotel with its amenities for editing.</summary>
    Task<Hotel?> FindAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// Returns whether the hotel is active and keeps it that way until the transaction ends. Bookings in the same
    /// hotel don't wait for each other.
    /// </summary>
    Task<bool> LockIfActiveAsync(int id, CancellationToken cancellationToken);

    /// <summary>Waits for running bookings in the hotel and holds back new ones until the transaction ends.</summary>
    Task LockForChangeAsync(int id, CancellationToken cancellationToken);

    void Add(Hotel hotel);
}
