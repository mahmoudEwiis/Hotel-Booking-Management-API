using HotelBooking.Domain.Common;

namespace HotelBooking.Domain.Entities;

public abstract class LookupEntity : BaseEntity
{
    public required string Name { get; set; }
}

// Managed by admins.
public class City : LookupEntity;
public class HotelCategory : LookupEntity;
public class RoomType : LookupEntity;
public class Amenity : LookupEntity;

// Fixed rows that mirror the enums the business rules are written against.
public class BookingStatusLookup : LookupEntity;
public class PaymentMethodLookup : LookupEntity;
public class PaymentStatusLookup : LookupEntity;
