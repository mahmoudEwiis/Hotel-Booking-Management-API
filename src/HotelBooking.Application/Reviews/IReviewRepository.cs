using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Reviews;

public interface IReviewRepository
{
    Task<PagedResult<HotelReview>> ListForHotelAsync(
        int hotelId, HotelReviewsRequest request, CancellationToken cancellationToken);
    Task<PagedResult<ReviewDetails>> ListAsync(ReviewListRequest request, CancellationToken cancellationToken);
    Task<ReviewDetails?> GetDetailsAsync(int id, CancellationToken cancellationToken);
    Task<Review?> FindAsync(int id, CancellationToken cancellationToken);
    Task<bool> ExistsForBookingAsync(int bookingId, CancellationToken cancellationToken);
    void Add(Review review);
    void Remove(Review review);
}
