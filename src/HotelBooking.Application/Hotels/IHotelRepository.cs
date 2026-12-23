using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Hotels;

public interface IHotelRepository
{
    Task<PagedResult<HotelSummary>> ListAsync(
        HotelListRequest request, bool includeInactive, CancellationToken cancellationToken);

    Task<HotelDetails?> GetDetailsAsync(int id, bool includeInactive, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(int id, bool includeInactive, CancellationToken cancellationToken);

    /// <summary>Loads the hotel with its amenities for editing.</summary>
    Task<Hotel?> FindAsync(int id, CancellationToken cancellationToken);

    void Add(Hotel hotel);
}
