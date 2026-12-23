using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Bookings;

/// <summary>The only way to change an existing booking or its payments.</summary>
public sealed class BookingEditor(
    IBookingRepository bookings, IRoomRepository rooms, IUnitOfWork unitOfWork, ICurrentUser currentUser)
{
    /// <summary>
    /// Locks the booking's room, loads the booking, applies the change and saves it. Two changes to the same
    /// booking therefore never run at the same time, and neither do a change and a new booking of the same room.
    /// </summary>
    public Task ChangeAsync(
        int id, Func<Booking, CancellationToken, Task> change, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            // A booking never moves to another room, so its room id is safe to read before the lock.
            var roomId = await bookings.GetRoomIdAsync(id, ct) ?? throw NotFound();
            await rooms.LockAsync(roomId, ct);

            var booking = await bookings.FindAsync(id, ct);
            if (booking is null || !(currentUser.IsAdmin || booking.UserId == currentUser.Id))
            {
                throw NotFound();
            }

            await change(booking, ct);
            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);

    // Also used for other customers' bookings, so nobody can find out which booking ids exist.
    public static NotFoundException NotFound() => new("Booking not found");
}
