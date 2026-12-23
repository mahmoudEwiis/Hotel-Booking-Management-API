using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Lookups;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Rooms;

public interface IRoomService
{
    Task<PagedResult<RoomSummary>> ListAsync(RoomListRequest request, CancellationToken cancellationToken);
    Task<PagedResult<RoomSummary>> ListForHotelAsync(
        int hotelId, RoomFilter filter, CancellationToken cancellationToken);
    Task<RoomDetails> GetAsync(int id, CancellationToken cancellationToken);
    Task<RoomDetails> CreateAsync(int hotelId, CreateRoomRequest request, CancellationToken cancellationToken);
    Task<RoomDetails> UpdateAsync(int id, UpdateRoomRequest request, CancellationToken cancellationToken);

    /// <summary>Deactivates the room. Its row stays because old bookings refer to it.</summary>
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}

public sealed class RoomService(
    IRoomRepository rooms,
    IHotelRepository hotels,
    ILookupRepository lookups,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser) : IRoomService
{
    public Task<PagedResult<RoomSummary>> ListAsync(RoomListRequest request, CancellationToken cancellationToken) =>
        rooms.ListAsync(request, request.HotelId, ShowInactive(request), cancellationToken);

    public async Task<PagedResult<RoomSummary>> ListForHotelAsync(
        int hotelId, RoomFilter filter, CancellationToken cancellationToken)
    {
        await RequireHotelAsync(hotelId, cancellationToken);
        return await rooms.ListAsync(filter, hotelId, ShowInactive(filter), cancellationToken);
    }

    public async Task<RoomDetails> GetAsync(int id, CancellationToken cancellationToken) =>
        await rooms.GetDetailsAsync(id, currentUser.IsAdmin, cancellationToken) ?? throw RoomNotFound();

    public async Task<RoomDetails> CreateAsync(
        int hotelId, CreateRoomRequest request, CancellationToken cancellationToken)
    {
        await RequireHotelAsync(hotelId, cancellationToken);

        var room = new Room { RoomNumber = "", HotelId = hotelId };
        await ApplyAsync(room, request, cancellationToken);
        rooms.Add(room);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetAsync(room.Id, cancellationToken);
    }

    public async Task<RoomDetails> UpdateAsync(
        int id, UpdateRoomRequest request, CancellationToken cancellationToken)
    {
        var room = await FindAsync(id, cancellationToken);
        await ApplyAsync(room, request, cancellationToken);
        room.IsActive = request.IsActive!.Value;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var room = await FindAsync(id, cancellationToken);
        room.IsActive = false;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task ApplyAsync(Room room, IRoomFields fields, CancellationToken cancellationToken)
    {
        var references = new ReferenceChecker(lookups);
        await references.RequireAsync<RoomType>(
            fields.RoomTypeId, nameof(fields.RoomTypeId), "Room type", cancellationToken);
        var amenities = await references.RequireManyAsync<Amenity>(
            fields.AmenityIds, nameof(fields.AmenityIds), "Amenities", cancellationToken);
        references.ThrowIfInvalid();

        room.RoomNumber = fields.RoomNumber.Trim();
        room.RoomTypeId = fields.RoomTypeId;
        room.Capacity = fields.Capacity;
        room.PricePerNight = fields.PricePerNight;
        room.Description = fields.Description?.Trim();
        room.Amenities.ReplaceWith(amenities);
    }

    private bool ShowInactive(RoomFilter filter) => filter.IncludeInactive && currentUser.IsAdmin;

    private async Task RequireHotelAsync(int hotelId, CancellationToken cancellationToken)
    {
        if (!await hotels.ExistsAsync(hotelId, currentUser.IsAdmin, cancellationToken))
        {
            throw new NotFoundException("Hotel not found");
        }
    }

    private async Task<Room> FindAsync(int id, CancellationToken cancellationToken) =>
        await rooms.FindAsync(id, cancellationToken) ?? throw RoomNotFound();

    private static NotFoundException RoomNotFound() => new("Room not found");
}
