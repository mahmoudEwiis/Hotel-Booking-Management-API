using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Rooms;

/// <summary>A room counts as active only while its hotel is active too.</summary>
public interface IRoomRepository
{
    Task<PagedResult<RoomSummary>> ListAsync(
        RoomFilter filter, int? hotelId, bool includeInactive, CancellationToken cancellationToken);

    Task<RoomDetails?> GetDetailsAsync(int id, bool includeInactive, CancellationToken cancellationToken);

    /// <summary>Loads the room with its amenities for editing.</summary>
    Task<Room?> FindAsync(int id, CancellationToken cancellationToken);

    void Add(Room room);
}
