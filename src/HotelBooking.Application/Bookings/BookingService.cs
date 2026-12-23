using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Common;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Bookings;

public interface IBookingService
{
    Task<PagedResult<BookingDto>> ListAsync(BookingListRequest request, CancellationToken cancellationToken);
    Task<PagedResult<BookingDto>> ListMineAsync(MyBookingsRequest request, CancellationToken cancellationToken);
    Task<BookingDto> GetAsync(int id, CancellationToken cancellationToken);
    Task<BookingDto> CreateAsync(CreateBookingRequest request, CancellationToken cancellationToken);
    Task<BookingDto> UpdateAsync(int id, UpdateBookingRequest request, CancellationToken cancellationToken);
    Task<BookingDto> ConfirmAsync(int id, CancellationToken cancellationToken);
    Task<BookingDto> CompleteAsync(int id, CancellationToken cancellationToken);
    Task<BookingDto> CancelAsync(int id, CancellationToken cancellationToken);
}

/// <summary>
/// Every change to a booking first locks its room, then reads the data it decides on. Requests for the same room
/// therefore run one after another, and the second one sees what the first one saved.
/// SQL Server has no constraint against overlapping dates, so bookings must not be written anywhere else.
/// </summary>
public sealed class BookingService(
    IBookingRepository bookings,
    IRoomRepository rooms,
    IHotelRepository hotels,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    BusinessClock clock) : IBookingService
{
    public Task<PagedResult<BookingDto>> ListAsync(BookingListRequest request, CancellationToken cancellationToken) =>
        bookings.ListAsync(request, cancellationToken);

    public Task<PagedResult<BookingDto>> ListMineAsync(
        MyBookingsRequest request, CancellationToken cancellationToken) =>
        bookings.ListAsync(new BookingListRequest
        {
            UserId = currentUser.Id,
            Status = request.Status,
            Page = request.Page,
            PageSize = request.PageSize
        }, cancellationToken);

    public async Task<BookingDto> GetAsync(int id, CancellationToken cancellationToken)
    {
        var booking = await bookings.GetDetailsAsync(id, cancellationToken);
        return booking is not null && CanAccess(booking.UserId) ? booking : throw BookingNotFound();
    }

    public async Task<BookingDto> CreateAsync(CreateBookingRequest request, CancellationToken cancellationToken)
    {
        var id = await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await rooms.LockAsync(request.RoomId, ct);
            var room = await rooms.FindAsync(request.RoomId, ct);
            if (room is not { IsActive: true } || !await hotels.LockIfActiveAsync(room.HotelId, ct))
            {
                throw new NotFoundException("Room not found");
            }

            var stay = new StayPeriod(request.CheckIn, request.CheckOut);
            var booking = Booking.Create(
                room, currentUser.Id, stay, request.NumberOfGuests, clock.Today, clock.Now, clock.HoldTime);
            await EnsureAvailableAsync(room.Id, stay, exceptBookingId: null, ct);

            bookings.Add(booking);
            await unitOfWork.SaveChangesAsync(ct);
            return booking.Id;
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public Task<BookingDto> UpdateAsync(
        int id, UpdateBookingRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, async (booking, ct) =>
        {
            var room = await rooms.FindAsync(booking.RoomId, ct) ?? throw new NotFoundException("Room not found");
            var stay = new StayPeriod(request.CheckIn, request.CheckOut);
            booking.ChangeStay(room, stay, request.NumberOfGuests, clock.Today, clock.Now);
            await EnsureAvailableAsync(room.Id, stay, booking.Id, ct);
        }, cancellationToken);

    public Task<BookingDto> ConfirmAsync(int id, CancellationToken cancellationToken) =>
        ChangeAsync(id, (booking, _) =>
        {
            booking.Confirm(clock.Now);
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<BookingDto> CompleteAsync(int id, CancellationToken cancellationToken) =>
        ChangeAsync(id, (booking, _) =>
        {
            booking.Complete(clock.Today);
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<BookingDto> CancelAsync(int id, CancellationToken cancellationToken) =>
        ChangeAsync(id, (booking, _) =>
        {
            booking.Cancel(clock.Today, clock.Now, currentUser.IsAdmin);
            return Task.CompletedTask;
        }, cancellationToken);

    private async Task<BookingDto> ChangeAsync(
        int id, Func<Booking, CancellationToken, Task> change, CancellationToken cancellationToken)
    {
        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            // A booking never moves to another room, so its room id is safe to read before the lock.
            var roomId = await bookings.GetRoomIdAsync(id, ct) ?? throw BookingNotFound();
            await rooms.LockAsync(roomId, ct);

            var booking = await bookings.FindAsync(id, ct);
            if (booking is null || !CanAccess(booking.UserId))
            {
                throw BookingNotFound();
            }

            await change(booking, ct);
            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    private async Task EnsureAvailableAsync(
        int roomId, StayPeriod stay, int? exceptBookingId, CancellationToken cancellationToken)
    {
        if (await bookings.HasOverlapAsync(roomId, stay, clock.Now, exceptBookingId, cancellationToken))
        {
            throw new ConflictException("Room is not available");
        }
    }

    private bool CanAccess(int ownerId) => currentUser.IsAdmin || ownerId == currentUser.Id;

    // Also used for other customers' bookings, so nobody can find out which booking ids exist.
    private static NotFoundException BookingNotFound() => new("Booking not found");
}
