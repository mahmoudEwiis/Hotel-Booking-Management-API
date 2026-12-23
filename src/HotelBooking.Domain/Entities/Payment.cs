using HotelBooking.Domain.Common;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Entities;

/// <summary>Created and changed only through its booking, which owns the rules.</summary>
public class Payment : BaseEntity
{
    private Payment()
    {
    }

    internal Payment(decimal amount, PaymentMethod method, DateTimeOffset now)
    {
        Amount = amount;
        PaymentMethodId = (int)method;
        StatusId = (int)PaymentStatus.Pending;
        CreatedAt = now;
    }

    public int BookingId { get; private set; }
    public Booking Booking { get; private set; } = null!;
    public decimal Amount { get; private set; }

    public int PaymentMethodId { get; private set; }
    public PaymentMethod Method => (PaymentMethod)PaymentMethodId;

    public int StatusId { get; private set; }
    public PaymentStatus Status => (PaymentStatus)StatusId;

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>A booking has at most one active payment.</summary>
    public bool IsActive => Status is PaymentStatus.Pending or PaymentStatus.Paid;

    internal void SetStatus(PaymentStatus status, DateTimeOffset now)
    {
        StatusId = (int)status;
        UpdatedAt = now;
    }
}
