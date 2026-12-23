using HotelBooking.Application.Common.Models;

namespace HotelBooking.Application.Payments;

public interface IPaymentRepository
{
    Task<PagedResult<PaymentDto>> ListForUserAsync(
        int userId, PaymentListRequest request, CancellationToken cancellationToken);

    /// <summary>Returns the payment if the user owns its booking. A null user id skips that check.</summary>
    Task<PaymentDto?> GetAsync(int id, int? ownerId, CancellationToken cancellationToken);
}
