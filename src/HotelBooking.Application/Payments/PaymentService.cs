using HotelBooking.Application.Bookings;
using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Payments;

public interface IPaymentService
{
    Task<PagedResult<PaymentDto>> ListMineAsync(PaymentListRequest request, CancellationToken cancellationToken);
    Task<PaymentDto> GetAsync(int id, CancellationToken cancellationToken);
    Task<PaymentDto> CreateAsync(CreatePaymentRequest request, CancellationToken cancellationToken);
    Task<PaymentDto> SettleAsync(int id, PaymentStatus status, CancellationToken cancellationToken);
}

/// <summary>Simulated payments: an admin decides the outcome instead of a payment gateway.</summary>
public sealed class PaymentService(
    IPaymentRepository payments, BookingEditor editor, ICurrentUser currentUser, BusinessClock clock) : IPaymentService
{
    public Task<PagedResult<PaymentDto>> ListMineAsync(
        PaymentListRequest request, CancellationToken cancellationToken) =>
        payments.ListForUserAsync(currentUser.Id, request, cancellationToken);

    public async Task<PaymentDto> GetAsync(int id, CancellationToken cancellationToken) =>
        await payments.GetAsync(id, currentUser.IsAdmin ? null : currentUser.Id, cancellationToken)
        ?? throw new NotFoundException("Payment not found");

    public async Task<PaymentDto> CreateAsync(CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        Payment payment = null!;
        await editor.ChangeAsync(request.BookingId, (booking, _) =>
        {
            // Admins can open every booking, but only the guest pays for it.
            if (booking.UserId != currentUser.Id)
            {
                throw BookingEditor.NotFound();
            }
            payment = booking.AddPayment(request.Method, clock.Now);
            return Task.CompletedTask;
        }, cancellationToken);

        return await GetAsync(payment.Id, cancellationToken);
    }

    public async Task<PaymentDto> SettleAsync(int id, PaymentStatus status, CancellationToken cancellationToken)
    {
        var bookingId = (await GetAsync(id, cancellationToken)).BookingId;
        await editor.ChangeAsync(bookingId, (booking, _) =>
        {
            booking.SettlePayment(id, status == PaymentStatus.Paid, clock.Now, clock.HoldTime);
            return Task.CompletedTask;
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }
}
