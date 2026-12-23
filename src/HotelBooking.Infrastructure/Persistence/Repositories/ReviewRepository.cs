using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Reviews;
using HotelBooking.Domain.Entities;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Persistence.Repositories;

public sealed class ReviewRepository(ApplicationDbContext db) : IReviewRepository
{
    public Task<PagedResult<HotelReview>> ListForHotelAsync(
        int hotelId, HotelReviewsRequest request, CancellationToken cancellationToken) =>
        db.Reviews
            .Where(r => r.HotelId == hotelId)
            .OrderByDescending(r => r.Id)
            .Select(r => new HotelReview(
                r.Id,
                // The first word of the full name. The added space covers names of one word.
                db.Users.Where(u => u.Id == r.UserId)
                    .Select(u => u.FullName.Substring(0, (u.FullName + " ").IndexOf(" ")))
                    .First(),
                r.Rating,
                r.Comment,
                r.CreatedAt,
                r.UpdatedAt))
            .ToPagedResultAsync(request, cancellationToken);

    public Task<PagedResult<ReviewDetails>> ListAsync(
        ReviewListRequest request, CancellationToken cancellationToken)
    {
        IQueryable<Review> query = db.Reviews;
        if (request.HotelId is { } hotelId)
        {
            query = query.Where(r => r.HotelId == hotelId);
        }
        if (request.UserId is { } userId)
        {
            query = query.Where(r => r.UserId == userId);
        }
        if (request.Rating is { } rating)
        {
            query = query.Where(r => r.Rating == rating);
        }

        return query
            .OrderByDescending(r => r.Id)
            .ProjectToType<ReviewDetails>()
            .ToPagedResultAsync(request, cancellationToken);
    }

    public Task<ReviewDetails?> GetDetailsAsync(int id, CancellationToken cancellationToken) =>
        db.Reviews.Where(r => r.Id == id).ProjectToType<ReviewDetails>().SingleOrDefaultAsync(cancellationToken);

    public Task<Review?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Reviews.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<bool> ExistsForBookingAsync(int bookingId, CancellationToken cancellationToken) =>
        db.Reviews.AnyAsync(r => r.BookingId == bookingId, cancellationToken);

    public void Add(Review review) => db.Reviews.Add(review);

    public void Remove(Review review) => db.Reviews.Remove(review);
}
