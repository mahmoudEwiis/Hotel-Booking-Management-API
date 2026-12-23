using FluentValidation;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Lookups;
using HotelBooking.Domain.Common;

namespace HotelBooking.Application.Rooms;

public sealed record RoomSummary(
    int Id,
    int HotelId,
    string HotelName,
    string RoomNumber,
    string RoomType,
    int Capacity,
    decimal PricePerNight,
    bool IsActive);

public sealed record RoomDetails(
    int Id,
    int HotelId,
    string HotelName,
    string RoomNumber,
    LookupDto RoomType,
    int Capacity,
    decimal PricePerNight,
    string? Description,
    IReadOnlyList<LookupDto> Amenities,
    bool IsActive);

public interface IRoomFields
{
    string RoomNumber { get; }
    int RoomTypeId { get; }
    int Capacity { get; }
    decimal PricePerNight { get; }
    string? Description { get; }
    IReadOnlyList<int> AmenityIds { get; }
}

public sealed record CreateRoomRequest(
    string RoomNumber, int RoomTypeId, int Capacity, decimal PricePerNight, string? Description,
    IReadOnlyList<int> AmenityIds)
    : IRoomFields;

/// <param name="RoomNumber">Room number, unique within the hotel.</param>
/// <param name="RoomTypeId">Id from the room types lookup.</param>
/// <param name="Capacity">Most guests the room can take.</param>
/// <param name="PricePerNight">Price for one night.</param>
/// <param name="Description">Optional description.</param>
/// <param name="AmenityIds">The full list of amenities. It replaces the current one.</param>
/// <param name="IsActive">Set to true to bring back a deleted room.</param>
public sealed record UpdateRoomRequest(
    string RoomNumber, int RoomTypeId, int Capacity, decimal PricePerNight, string? Description,
    IReadOnlyList<int> AmenityIds, bool? IsActive)
    : IRoomFields;

/// <summary>What a room has to offer to match a search.</summary>
public abstract class RoomCriteria : PagedRequest, IPriceRange
{
    public int? RoomTypeId { get; init; }

    /// <summary>Only rooms that can take at least this many guests.</summary>
    public int? Guests { get; init; }
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }
}

/// <summary>Filters for the rooms of one hotel.</summary>
public class RoomFilter : RoomCriteria
{
    /// <summary>Also return deleted rooms. Ignored unless the caller is an admin.</summary>
    public bool IncludeInactive { get; init; }
}

public sealed class RoomListRequest : RoomFilter
{
    public int? HotelId { get; init; }
}

public sealed class RoomAvailabilityRequest : RoomCriteria
{
    /// <summary>First night, for example 2027-01-10.</summary>
    public DateOnly? CheckIn { get; init; }

    /// <summary>Day of departure. The room is free for another guest from this date.</summary>
    public DateOnly? CheckOut { get; init; }
    public int? HotelId { get; init; }
    public int? CityId { get; init; }
}

/// <summary>Where and when to look for rooms.</summary>
public sealed record RoomScope(
    int? HotelId = null, int? CityId = null, StayPeriod? AvailableFor = null, bool IncludeInactive = false);

public sealed class CreateRoomRequestValidator : AbstractValidator<CreateRoomRequest>
{
    public CreateRoomRequestValidator() => Include(new RoomFieldsValidator());
}

public sealed class UpdateRoomRequestValidator : AbstractValidator<UpdateRoomRequest>
{
    public UpdateRoomRequestValidator()
    {
        Include(new RoomFieldsValidator());
        RuleFor(r => r.IsActive).NotNull();
    }
}

public sealed class RoomFieldsValidator : AbstractValidator<IRoomFields>
{
    public RoomFieldsValidator()
    {
        RuleFor(r => r.RoomNumber).NotEmpty().MaximumLength(20);
        RuleFor(r => r.RoomTypeId).GreaterThan(0);
        RuleFor(r => r.Capacity).InclusiveBetween(1, 50);
        RuleFor(r => r.PricePerNight).GreaterThan(0).LessThanOrEqualTo(1_000_000).PrecisionScale(9, 2, true);
        RuleFor(r => r.Description).MaximumLength(2000);
        RuleFor(r => r.AmenityIds).NotNull().Must(ids => ids is null || ids.Count <= 100)
            .WithMessage("A room can have at most 100 amenities");
    }
}

public sealed class RoomCriteriaValidator : PagedRequestValidator<RoomCriteria>
{
    public RoomCriteriaValidator()
    {
        Include(new PriceRangeValidator());
        RuleFor(r => r.Guests).GreaterThan(0);
    }
}

public sealed class RoomFilterValidator : AbstractValidator<RoomFilter>
{
    public RoomFilterValidator() => Include(new RoomCriteriaValidator());
}

public sealed class RoomListRequestValidator : AbstractValidator<RoomListRequest>
{
    public RoomListRequestValidator() => Include(new RoomCriteriaValidator());
}

public sealed class RoomAvailabilityRequestValidator : AbstractValidator<RoomAvailabilityRequest>
{
    public RoomAvailabilityRequestValidator()
    {
        Include(new RoomCriteriaValidator());
        RuleFor(r => r.CheckIn).NotNull();
        RuleFor(r => r.CheckOut).NotNull().GreaterThan(r => r.CheckIn)
            .WithMessage("Check-out is required and must be after check-in");
    }
}
