using FluentValidation;
using HotelBooking.Application.Common.Models;

namespace HotelBooking.Application.Hotels;

public enum HotelSort
{
    Name,
    Price
}

/// <param name="Id">Hotel id.</param>
/// <param name="Name">Hotel name.</param>
/// <param name="Address">Street address.</param>
/// <param name="City">City name.</param>
/// <param name="Category">Category name.</param>
/// <param name="PriceFrom">Lowest price per night among the matching rooms.</param>
/// <param name="MatchingRooms">How many rooms match the search.</param>
public sealed record HotelSearchResult(
    int Id, string Name, string Address, string City, string Category, decimal PriceFrom, int MatchingRooms);

/// <summary>Finds hotels with at least one room that matches all the room filters.</summary>
public sealed class HotelSearchRequest : PagedRequest, IPriceRange
{
    /// <summary>Part of the hotel name.</summary>
    public string? Name { get; init; }
    public int? CityId { get; init; }
    public int? CategoryId { get; init; }
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }

    /// <summary>First night. Send it together with checkOut to see only rooms that are free.</summary>
    public DateOnly? CheckIn { get; init; }
    public DateOnly? CheckOut { get; init; }
    public int? Guests { get; init; }
    public HotelSort SortBy { get; init; }
}

public sealed class HotelSearchRequestValidator : PagedRequestValidator<HotelSearchRequest>
{
    public HotelSearchRequestValidator()
    {
        Include(new PriceRangeValidator());
        RuleFor(r => r.Name).MaximumLength(150);
        RuleFor(r => r.Guests).GreaterThan(0);
        RuleFor(r => r.CheckIn).NotNull().When(r => r.CheckOut is not null)
            .WithMessage("Send check-in and check-out together");
        RuleFor(r => r.CheckOut).NotNull().When(r => r.CheckIn is not null)
            .WithMessage("Send check-in and check-out together");
        RuleFor(r => r.CheckOut).GreaterThan(r => r.CheckIn).When(r => r.CheckIn is not null)
            .WithMessage("Check-out must be after check-in");
    }
}
