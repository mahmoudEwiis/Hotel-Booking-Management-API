using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Persistence.Repositories;

public sealed class RoomRepository(ApplicationDbContext db) : IRoomRepository
{
    public Task<PagedResult<RoomSummary>> ListAsync(
        RoomFilter filter, int? hotelId, bool includeInactive, CancellationToken cancellationToken)
    {
        var query = VisibleRooms(includeInactive);

        if (hotelId is not null)
        {
            query = query.Where(r => r.HotelId == hotelId);
        }
        if (filter.RoomTypeId is { } roomTypeId)
        {
            query = query.Where(r => r.RoomTypeId == roomTypeId);
        }
        if (filter.Guests is { } guests)
        {
            query = query.Where(r => r.Capacity >= guests);
        }
        if (filter.MinPrice is { } minPrice)
        {
            query = query.Where(r => r.PricePerNight >= minPrice);
        }
        if (filter.MaxPrice is { } maxPrice)
        {
            query = query.Where(r => r.PricePerNight <= maxPrice);
        }

        return query
            .OrderBy(r => r.PricePerNight).ThenBy(r => r.Id)
            .ProjectToType<RoomSummary>()
            .ToPagedResultAsync(filter, cancellationToken);
    }

    public Task<RoomDetails?> GetDetailsAsync(int id, bool includeInactive, CancellationToken cancellationToken) =>
        VisibleRooms(includeInactive)
            .Where(r => r.Id == id)
            .ProjectToType<RoomDetails>()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Room?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Rooms.Include(r => r.Amenities).SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public void Add(Room room) => db.Rooms.Add(room);

    private IQueryable<Room> VisibleRooms(bool includeInactive) =>
        db.Rooms.Where(r => includeInactive || (r.IsActive && r.Hotel.IsActive));
}
