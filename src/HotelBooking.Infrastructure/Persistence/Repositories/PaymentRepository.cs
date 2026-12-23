using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Payments;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Persistence.Repositories;

public sealed class PaymentRepository(ApplicationDbContext db) : IPaymentRepository
{
    public Task<PagedResult<PaymentDto>> ListForUserAsync(
        int userId, PaymentListRequest request, CancellationToken cancellationToken)
    {
        var query = db.Payments.Where(p => p.Booking.UserId == userId);
        if (request.Status is { } status)
        {
            query = query.Where(p => p.StatusId == (int)status);
        }

        return query
            .OrderByDescending(p => p.Id)
            .ProjectToType<PaymentDto>()
            .ToPagedResultAsync(request, cancellationToken);
    }

    public Task<PaymentDto?> GetAsync(int id, int? ownerId, CancellationToken cancellationToken) =>
        db.Payments
            .Where(p => p.Id == id && (ownerId == null || p.Booking.UserId == ownerId))
            .ProjectToType<PaymentDto>()
            .SingleOrDefaultAsync(cancellationToken);
}
