using FluentValidation;
using HotelBooking.Application.Common.Models;

namespace HotelBooking.Application.Reviews;

/// <summary>What the public sees. The author is a first name only.</summary>
public sealed record HotelReview(
    int Id, string Author, int Rating, string? Comment, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt);

public sealed record ReviewDetails(
    int Id,
    int HotelId,
    string HotelName,
    int UserId,
    int BookingId,
    int Rating,
    string? Comment,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public sealed record CreateReviewRequest(int BookingId, int Rating, string? Comment);

public sealed record UpdateReviewRequest(int Rating, string? Comment);

public sealed class HotelReviewsRequest : PagedRequest;

public sealed class ReviewListRequest : PagedRequest
{
    public int? HotelId { get; init; }
    public int? UserId { get; init; }
    public int? Rating { get; init; }
}

public sealed class CreateReviewRequestValidator : AbstractValidator<CreateReviewRequest>
{
    public CreateReviewRequestValidator()
    {
        RuleFor(r => r.BookingId).GreaterThan(0);
        RuleFor(r => r.Rating).InclusiveBetween(1, 5);
        RuleFor(r => r.Comment).MaximumLength(2000);
    }
}

public sealed class UpdateReviewRequestValidator : AbstractValidator<UpdateReviewRequest>
{
    public UpdateReviewRequestValidator()
    {
        RuleFor(r => r.Rating).InclusiveBetween(1, 5);
        RuleFor(r => r.Comment).MaximumLength(2000);
    }
}

public sealed class HotelReviewsRequestValidator : PagedRequestValidator<HotelReviewsRequest>;

public sealed class ReviewListRequestValidator : PagedRequestValidator<ReviewListRequest>
{
    public ReviewListRequestValidator() => RuleFor(r => r.Rating).InclusiveBetween(1, 5);
}
