using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Persistence.Repositories;

public sealed class RoomRepository(ApplicationDbContext db) : IRoomRepository
{
    public Task<PagedResult<RoomSummary>> ListAsync(
        RoomCriteria criteria, RoomScope scope, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var query = VisibleRooms(scope.IncludeInactive)
            .Matching(criteria)
            .AvailableFor(db, scope.AvailableFor, now);

        if (scope.HotelId is { } hotelId)
        {
            query = query.Where(r => r.HotelId == hotelId);
        }
        if (scope.CityId is { } cityId)
        {
            query = query.Where(r => r.Hotel.CityId == cityId);
        }

        return query
            .OrderBy(r => r.PricePerNight).ThenBy(r => r.Id)
            .ProjectToType<RoomSummary>()
            .ToPagedResultAsync(criteria, cancellationToken);
    }

    public Task<RoomDetails?> GetDetailsAsync(int id, bool includeInactive, CancellationToken cancellationToken) =>
        VisibleRooms(includeInactive)
            .Where(r => r.Id == id)
            .ProjectToType<RoomDetails>()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Room?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Rooms.Include(r => r.Amenities).SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    // The row is not used, because it may have been read before the wait ended. SELECT * makes SQL Server lock
    // the row itself and not just an index entry.
    public Task LockAsync(int id, CancellationToken cancellationToken) =>
        db.Rooms
            .FromSql($"SELECT * FROM Rooms WITH (UPDLOCK, ROWLOCK) WHERE Id = {id}")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

    public void Add(Room room) => db.Rooms.Add(room);

    private IQueryable<Room> VisibleRooms(bool includeInactive) =>
        db.Rooms.Where(r => includeInactive || (r.IsActive && r.Hotel.IsActive));
}
