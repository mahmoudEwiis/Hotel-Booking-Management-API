using HotelBooking.Application.Bookings;
using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Lookups;
using HotelBooking.Domain.Common;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Rooms;

public interface IRoomService
{
    Task<PagedResult<RoomSummary>> ListAsync(RoomListRequest request, CancellationToken cancellationToken);
    Task<PagedResult<RoomSummary>> ListAvailableAsync(
        RoomAvailabilityRequest request, CancellationToken cancellationToken);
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
    IBookingRepository bookings,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    BusinessClock clock) : IRoomService
{
    public Task<PagedResult<RoomSummary>> ListAsync(RoomListRequest request, CancellationToken cancellationToken) =>
        rooms.ListAsync(
            request,
            new RoomScope(HotelId: request.HotelId, IncludeInactive: ShowInactive(request)),
            clock.Now,
            cancellationToken);

    public Task<PagedResult<RoomSummary>> ListAvailableAsync(
        RoomAvailabilityRequest request, CancellationToken cancellationToken)
    {
        var stay = new StayPeriod(request.CheckIn!.Value, request.CheckOut!.Value);
        stay.EnsureBookable(clock.Today);
        return rooms.ListAsync(
            request, new RoomScope(request.HotelId, request.CityId, stay), clock.Now, cancellationToken);
    }

    public async Task<PagedResult<RoomSummary>> ListForHotelAsync(
        int hotelId, RoomFilter filter, CancellationToken cancellationToken)
    {
        await RequireHotelAsync(hotelId, cancellationToken);
        var scope = new RoomScope(HotelId: hotelId, IncludeInactive: ShowInactive(filter));
        return await rooms.ListAsync(filter, scope, clock.Now, cancellationToken);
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
        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await rooms.LockAsync(id, ct);
            var room = await FindAsync(id, ct);
            await ApplyAsync(room, request, ct);
            await SetActiveAsync(room, request.IsActive!.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await rooms.LockAsync(id, ct);
            await SetActiveAsync(await FindAsync(id, ct), false, ct);
            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);

    /// <summary>Needs the room lock, so that no booking can slip in after the check.</summary>
    private async Task SetActiveAsync(Room room, bool isActive, CancellationToken cancellationToken)
    {
        if (room.IsActive && !isActive &&
            await bookings.RoomHasUpcomingAsync(room.Id, clock.Today, clock.Now, cancellationToken))
        {
            throw new ConflictException("The room has current or upcoming bookings");
        }
        room.IsActive = isActive;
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
