using HotelBooking.Domain.Common;

namespace HotelBooking.Domain.Entities;

public class Hotel : BaseEntity
{
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string Address { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }

    public int CityId { get; set; }
    public City City { get; set; } = null!;

    public int CategoryId { get; set; }
    public HotelCategory Category { get; set; } = null!;

    public List<Amenity> Amenities { get; } = [];
    public List<Room> Rooms { get; } = [];
    public List<Review> Reviews { get; } = [];
}
