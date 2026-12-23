using HotelBooking.Domain.Common;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Entities;

public class Review : BaseEntity
{
    private Review()
    {
    }

    public int UserId { get; private set; }
    public int HotelId { get; private set; }
    public Hotel Hotel { get; private set; } = null!;
    public int BookingId { get; private set; }
    public int Rating { get; private set; }
    public string? Comment { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    public static Review Create(Booking booking, int hotelId, int rating, string? comment, DateTimeOffset now)
    {
        if (booking.Status != BookingStatus.Completed)
        {
            throw new InvalidStateException("Only a completed stay can be reviewed");
        }

        var review = new Review
        {
            UserId = booking.UserId,
            HotelId = hotelId,
            BookingId = booking.Id,
            CreatedAt = now
        };
        review.SetContent(rating, comment);
        return review;
    }

    public void Edit(int rating, string? comment, DateTimeOffset now)
    {
        SetContent(rating, comment);
        UpdatedAt = now;
    }

    private void SetContent(int rating, string? comment)
    {
        if (rating is < 1 or > 5)
        {
            throw new BusinessRuleException("Rating must be from 1 to 5");
        }
        Rating = rating;
        Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
    }
}
