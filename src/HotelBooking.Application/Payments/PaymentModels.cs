using FluentValidation;
using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Payments;

public sealed record PaymentDto(
    int Id,
    int BookingId,
    decimal Amount,
    PaymentMethod Method,
    PaymentStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public sealed record CreatePaymentRequest(int BookingId, PaymentMethod Method);

/// <param name="Status">Paid or Failed. Refunds happen by cancelling the booking.</param>
public sealed record UpdatePaymentStatusRequest(PaymentStatus Status);

public sealed class PaymentListRequest : PagedRequest
{
    public PaymentStatus? Status { get; init; }
}

public sealed class CreatePaymentRequestValidator : AbstractValidator<CreatePaymentRequest>
{
    public CreatePaymentRequestValidator()
    {
        RuleFor(r => r.BookingId).GreaterThan(0);
        RuleFor(r => r.Method).IsInEnum();
    }
}

public sealed class UpdatePaymentStatusRequestValidator : AbstractValidator<UpdatePaymentStatusRequest>
{
    public UpdatePaymentStatusRequestValidator() =>
        RuleFor(r => r.Status).Must(status => status is PaymentStatus.Paid or PaymentStatus.Failed)
            .WithMessage("Status must be Paid or Failed");
}

public sealed class PaymentListRequestValidator : PagedRequestValidator<PaymentListRequest>;
