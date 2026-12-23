using FluentValidation;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Payments;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Bookings;

public sealed record BookingDto(
    int Id,
    int UserId,
    int HotelId,
    string HotelName,
    int RoomId,
    string RoomNumber,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int NumberOfGuests,
    decimal PricePerNight,
    decimal TotalAmount,
    BookingStatus Status,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CancelledAt,
    PaymentDto? LatestPayment)
{
    public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;
}

public sealed record CreateBookingRequest(int RoomId, DateOnly CheckIn, DateOnly CheckOut, int NumberOfGuests);

public sealed record UpdateBookingRequest(DateOnly CheckIn, DateOnly CheckOut, int NumberOfGuests);

public class MyBookingsRequest : PagedRequest
{
    public BookingStatus? Status { get; init; }
}

public sealed class BookingListRequest : MyBookingsRequest
{
    public int? UserId { get; init; }
    public int? HotelId { get; init; }
    public int? RoomId { get; init; }
}

public sealed class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingRequestValidator()
    {
        RuleFor(r => r.RoomId).GreaterThan(0);
        RuleFor(r => r.CheckIn).NotEmpty();
        RuleFor(r => r.CheckOut).NotEmpty().GreaterThan(r => r.CheckIn).WithMessage(StayMessages.Order);
        RuleFor(r => r.NumberOfGuests).GreaterThan(0);
    }
}

public sealed class UpdateBookingRequestValidator : AbstractValidator<UpdateBookingRequest>
{
    public UpdateBookingRequestValidator()
    {
        RuleFor(r => r.CheckIn).NotEmpty();
        RuleFor(r => r.CheckOut).NotEmpty().GreaterThan(r => r.CheckIn).WithMessage(StayMessages.Order);
        RuleFor(r => r.NumberOfGuests).GreaterThan(0);
    }
}

public sealed class MyBookingsRequestValidator : PagedRequestValidator<MyBookingsRequest>;

public sealed class BookingListRequestValidator : PagedRequestValidator<BookingListRequest>;

internal static class StayMessages
{
    public const string Order = "Check-out must be after check-in";
}
