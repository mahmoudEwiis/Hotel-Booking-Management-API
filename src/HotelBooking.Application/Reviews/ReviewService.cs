using HotelBooking.Application.Bookings;
using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Reviews;

public interface IReviewService
{
    Task<PagedResult<HotelReview>> ListForHotelAsync(
        int hotelId, HotelReviewsRequest request, CancellationToken cancellationToken);
    Task<PagedResult<ReviewDetails>> ListAsync(ReviewListRequest request, CancellationToken cancellationToken);
    Task<ReviewDetails> CreateAsync(CreateReviewRequest request, CancellationToken cancellationToken);
    Task<ReviewDetails> UpdateAsync(int id, UpdateReviewRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}

public sealed class ReviewService(
    IReviewRepository reviews,
    IBookingRepository bookings,
    IHotelRepository hotels,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    BusinessClock clock) : IReviewService
{
    public async Task<PagedResult<HotelReview>> ListForHotelAsync(
        int hotelId, HotelReviewsRequest request, CancellationToken cancellationToken)
    {
        if (!await hotels.ExistsAsync(hotelId, currentUser.IsAdmin, cancellationToken))
        {
            throw new NotFoundException("Hotel not found");
        }
        return await reviews.ListForHotelAsync(hotelId, request, cancellationToken);
    }

    public Task<PagedResult<ReviewDetails>> ListAsync(
        ReviewListRequest request, CancellationToken cancellationToken) =>
        reviews.ListAsync(request, cancellationToken);

    // Needs no room lock: a completed booking never changes again, and a unique index allows one review for it.
    public async Task<ReviewDetails> CreateAsync(CreateReviewRequest request, CancellationToken cancellationToken)
    {
        var booking = await bookings.FindAsync(request.BookingId, cancellationToken);
        if (booking is null || booking.UserId != currentUser.Id)
        {
            throw BookingEditor.NotFound();
        }

        var hotelId = (await bookings.GetDetailsAsync(booking.Id, cancellationToken))!.HotelId;
        var review = Review.Create(booking, hotelId, request.Rating, request.Comment, clock.Now);
        if (await reviews.ExistsForBookingAsync(booking.Id, cancellationToken))
        {
            throw new ConflictException("This booking already has a review");
        }

        reviews.Add(review);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetAsync(review.Id, cancellationToken);
    }

    public async Task<ReviewDetails> UpdateAsync(
        int id, UpdateReviewRequest request, CancellationToken cancellationToken)
    {
        var review = await FindAsync(id, cancellationToken);
        if (review.UserId != currentUser.Id)
        {
            throw new ForbiddenException("Only the author can edit a review");
        }

        review.Edit(request.Rating, request.Comment, clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var review = await FindAsync(id, cancellationToken);
        if (review.UserId != currentUser.Id && !currentUser.IsAdmin)
        {
            throw new ForbiddenException("Only the author or an admin can delete a review");
        }

        reviews.Remove(review);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<Review> FindAsync(int id, CancellationToken cancellationToken) =>
        await reviews.FindAsync(id, cancellationToken) ?? throw ReviewNotFound();

    private async Task<ReviewDetails> GetAsync(int id, CancellationToken cancellationToken) =>
        await reviews.GetDetailsAsync(id, cancellationToken) ?? throw ReviewNotFound();

    private static NotFoundException ReviewNotFound() => new("Review not found");
}
