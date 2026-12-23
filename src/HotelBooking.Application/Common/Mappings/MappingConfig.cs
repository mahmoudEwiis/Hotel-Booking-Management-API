using System.Linq.Expressions;
using HotelBooking.Application.Bookings;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Payments;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using Mapster;

namespace HotelBooking.Application.Common.Mappings;

public sealed class MappingConfig : IRegister
{
    /// <summary>The average rating with one decimal, or null without reviews.</summary>
    public static readonly Expression<Func<Hotel, decimal?>> AverageRating = hotel =>
        hotel.Reviews.Any() ? Math.Round(hotel.Reviews.Average(r => (decimal)r.Rating), 1) : null;

    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Hotel, HotelSummary>()
            .Map(dto => dto.City, hotel => hotel.City.Name)
            .Map(dto => dto.Category, hotel => hotel.Category.Name)
            .Map(dto => dto.AverageRating, AverageRating)
            .Map(dto => dto.ReviewCount, hotel => hotel.Reviews.Count);

        config.NewConfig<Hotel, HotelDetails>()
            .Map(dto => dto.AverageRating, AverageRating)
            .Map(dto => dto.ReviewCount, hotel => hotel.Reviews.Count);

        config.NewConfig<Room, RoomSummary>()
            .Map(dto => dto.RoomType, room => room.RoomType.Name);

        config.NewConfig<Payment, PaymentDto>()
            .Map(dto => dto.Method, payment => (PaymentMethod)payment.PaymentMethodId)
            .Map(dto => dto.Status, payment => (PaymentStatus)payment.StatusId);

        config.NewConfig<Booking, BookingDto>()
            .Map(dto => dto.Status, booking => (BookingStatus)booking.StatusId)
            .Map(dto => dto.RoomNumber, booking => booking.Room.RoomNumber)
            .Map(dto => dto.HotelId, booking => booking.Room.HotelId)
            .Map(dto => dto.HotelName, booking => booking.Room.Hotel.Name)
            .Map(dto => dto.LatestPayment, booking => booking.Payments
                .OrderByDescending(p => p.Id)
                .Select(p => new PaymentDto(
                    p.Id, p.BookingId, p.Amount, (PaymentMethod)p.PaymentMethodId, (PaymentStatus)p.StatusId,
                    p.CreatedAt, p.UpdatedAt))
                .FirstOrDefault());
    }
}
