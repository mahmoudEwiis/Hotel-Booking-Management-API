using HotelBooking.Application.Bookings;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using Mapster;

namespace HotelBooking.Application.Common.Mappings;

public sealed class MappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Hotel, HotelSummary>()
            .Map(dto => dto.City, hotel => hotel.City.Name)
            .Map(dto => dto.Category, hotel => hotel.Category.Name);

        config.NewConfig<Room, RoomSummary>()
            .Map(dto => dto.RoomType, room => room.RoomType.Name);

        config.NewConfig<Booking, BookingDto>()
            .Map(dto => dto.Status, booking => (BookingStatus)booking.StatusId)
            .Map(dto => dto.RoomNumber, booking => booking.Room.RoomNumber)
            .Map(dto => dto.HotelId, booking => booking.Room.HotelId)
            .Map(dto => dto.HotelName, booking => booking.Room.Hotel.Name);
    }
}
