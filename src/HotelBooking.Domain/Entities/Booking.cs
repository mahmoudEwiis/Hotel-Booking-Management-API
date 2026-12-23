using System.Linq.Expressions;
using HotelBooking.Domain.Common;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Entities;

public class Booking : BaseEntity
{
    private readonly List<Payment> _payments = [];

    private Booking()
    {
    }

    public int UserId { get; private set; }
    public int RoomId { get; private set; }
    public Room Room { get; private set; } = null!;

    public DateOnly CheckIn { get; private set; }
    public DateOnly CheckOut { get; private set; }
    public int NumberOfGuests { get; private set; }

    /// <summary>The room's price when it was booked. Later price changes don't affect the booking.</summary>
    public decimal PricePerNight { get; private set; }
    public decimal TotalAmount { get; private set; }

    /// <summary>Stored as a number so it can reference the BookingStatuses table.</summary>
    public int StatusId { get; private set; }
    public BookingStatus Status => (BookingStatus)StatusId;

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>When a pending booking stops holding the room. Null means it holds until its status changes.</summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    public IReadOnlyCollection<Payment> Payments => _payments;
    public Payment? ActivePayment => _payments.SingleOrDefault(payment => payment.IsActive);

    /// <summary>The bookings that keep others from booking the room for the same nights.</summary>
    public static Expression<Func<Booking, bool>> HoldsRoom(DateTimeOffset now) => booking =>
        booking.StatusId == (int)BookingStatus.Confirmed ||
        (booking.StatusId == (int)BookingStatus.Pending && (booking.ExpiresAt == null || booking.ExpiresAt > now));

    public static Booking Create(
        Room room, int userId, StayPeriod stay, int guests, DateOnly today, DateTimeOffset now, TimeSpan holdTime)
    {
        stay.EnsureBookable(today);

        var booking = new Booking
        {
            UserId = userId,
            RoomId = room.Id,
            PricePerNight = room.PricePerNight,
            StatusId = (int)BookingStatus.Pending,
            CreatedAt = now,
            ExpiresAt = now + holdTime
        };
        booking.SetStay(room, stay, guests);
        return booking;
    }

    public void ChangeStay(Room room, StayPeriod stay, int guests, DateOnly today, DateTimeOffset now)
    {
        if (Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
        {
            throw new InvalidStateException($"A {StatusName} booking can't be changed");
        }
        EnsureNotExpired(now);
        if (ActivePayment is not null)
        {
            throw new InvalidStateException("A booking with an active payment can't be changed");
        }

        // A guest who already checked in keeps the original date, for example to extend the stay.
        if (stay.CheckIn == CheckIn)
        {
            stay.EnsureValidLength();
        }
        else
        {
            stay.EnsureBookable(today);
        }
        if (stay.CheckOut < today)
        {
            throw new BusinessRuleException("Check-out must not be in the past");
        }

        SetStay(room, stay, guests);
    }

    public void Confirm(DateTimeOffset now)
    {
        EnsureStatus(BookingStatus.Pending, "confirmed");
        EnsureNotExpired(now);
        if (ActivePayment is not ({ Status: PaymentStatus.Paid } or { Method: PaymentMethod.Cash }))
        {
            throw new InvalidStateException("The booking must be paid, or have a cash payment, to be confirmed");
        }
        StatusId = (int)BookingStatus.Confirmed;
        ExpiresAt = null;
    }

    public void Complete(DateOnly today)
    {
        EnsureStatus(BookingStatus.Confirmed, "completed");
        if (today < CheckOut)
        {
            throw new InvalidStateException("A booking can't be completed before its check-out date");
        }
        if (ActivePayment is not { Status: PaymentStatus.Paid })
        {
            throw new InvalidStateException("The booking must be paid to be completed");
        }
        StatusId = (int)BookingStatus.Completed;
    }

    public void Cancel(DateOnly today, DateTimeOffset now, bool byAdmin)
    {
        if (Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
        {
            throw new InvalidStateException($"A {StatusName} booking can't be cancelled");
        }
        if (!byAdmin && today >= CheckIn)
        {
            throw new InvalidStateException("A booking can only be cancelled before its check-in date");
        }
        StatusId = (int)BookingStatus.Cancelled;
        CancelledAt = now;
        ExpiresAt = null;
        ActivePayment?.SetStatus(
            ActivePayment.Status == PaymentStatus.Paid ? PaymentStatus.Refunded : PaymentStatus.Failed, now);
    }

    /// <summary>Records a payment for the full amount. The booking then holds the room until the payment is settled.</summary>
    public Payment AddPayment(PaymentMethod method, DateTimeOffset now)
    {
        if (Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
        {
            throw new InvalidStateException($"A {StatusName} booking can't be paid");
        }
        EnsureNotExpired(now);
        if (ActivePayment is not null)
        {
            throw new InvalidStateException("The booking already has an active payment");
        }

        var payment = new Payment(TotalAmount, method, now);
        _payments.Add(payment);
        ExpiresAt = null;
        return payment;
    }

    /// <summary>Marks a pending payment as paid or failed. After a failure the customer gets a new hold time to retry.</summary>
    public void SettlePayment(int paymentId, bool paid, DateTimeOffset now, TimeSpan holdTime)
    {
        var payment = _payments.Single(p => p.Id == paymentId);
        if (payment.Status != PaymentStatus.Pending)
        {
            throw new InvalidStateException($"A {payment.Status.ToString().ToLowerInvariant()} payment can't be changed");
        }

        payment.SetStatus(paid ? PaymentStatus.Paid : PaymentStatus.Failed, now);
        if (!paid && Status == BookingStatus.Pending)
        {
            ExpiresAt = now + holdTime;
        }
    }

    private string StatusName => Status.ToString().ToLowerInvariant();

    private void SetStay(Room room, StayPeriod stay, int guests)
    {
        if (guests < 1 || guests > room.Capacity)
        {
            throw new BusinessRuleException($"The room takes 1 to {room.Capacity} guests");
        }
        CheckIn = stay.CheckIn;
        CheckOut = stay.CheckOut;
        NumberOfGuests = guests;
        TotalAmount = PricePerNight * stay.Nights;
    }

    private void EnsureStatus(BookingStatus required, string action)
    {
        if (Status != required)
        {
            throw new InvalidStateException($"A {StatusName} booking can't be {action}");
        }
    }

    private void EnsureNotExpired(DateTimeOffset now)
    {
        if (Status == BookingStatus.Pending && ExpiresAt <= now)
        {
            throw new InvalidStateException("The booking has expired");
        }
    }
}
