using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Rooms;

/// <summary>A room counts as active only while its hotel is active too.</summary>
public interface IRoomRepository
{
    Task<PagedResult<RoomSummary>> ListAsync(
        RoomCriteria criteria, RoomScope scope, DateTimeOffset now, CancellationToken cancellationToken);

    Task<RoomDetails?> GetDetailsAsync(int id, bool includeInactive, CancellationToken cancellationToken);

    /// <summary>Loads the room with its amenities for editing.</summary>
    Task<Room?> FindAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// Makes other transactions that lock the same room wait until this one ends. Call it first in a transaction,
    /// then read the data. Does nothing if the room doesn't exist.
    /// </summary>
    Task LockAsync(int id, CancellationToken cancellationToken);

    void Add(Room room);
}
