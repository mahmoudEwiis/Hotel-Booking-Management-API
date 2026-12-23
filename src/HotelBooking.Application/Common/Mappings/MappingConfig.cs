using HotelBooking.Application.Hotels;
using HotelBooking.Domain.Entities;
using Mapster;

namespace HotelBooking.Application.Common.Mappings;

public sealed class MappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Hotel, HotelSummary>()
            .Map(dto => dto.City, hotel => hotel.City.Name)
            .Map(dto => dto.Category, hotel => hotel.Category.Name);
    }
}
