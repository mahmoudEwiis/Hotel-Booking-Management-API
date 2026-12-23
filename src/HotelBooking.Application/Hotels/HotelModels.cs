using FluentValidation;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Lookups;

namespace HotelBooking.Application.Hotels;

public sealed record HotelSummary(int Id, string Name, string Address, string City, string Category, bool IsActive,
    decimal? AverageRating, int ReviewCount);

public sealed record HotelDetails(
    int Id,
    string Name,
    string? Description,
    string Address,
    LookupDto City,
    LookupDto Category,
    IReadOnlyList<LookupDto> Amenities,
    bool IsActive,
    decimal? AverageRating,
    int ReviewCount);

public interface IHotelFields
{
    string Name { get; }
    string? Description { get; }
    string Address { get; }
    int CityId { get; }
    int CategoryId { get; }
    IReadOnlyList<int> AmenityIds { get; }
}

public sealed record CreateHotelRequest(
    string Name, string? Description, string Address, int CityId, int CategoryId, IReadOnlyList<int> AmenityIds)
    : IHotelFields;

/// <param name="Name">Hotel name, unique within its city.</param>
/// <param name="Description">Optional description.</param>
/// <param name="Address">Street address.</param>
/// <param name="CityId">Id from the cities lookup.</param>
/// <param name="CategoryId">Id from the hotel categories lookup.</param>
/// <param name="AmenityIds">The full list of amenities. It replaces the current one.</param>
/// <param name="IsActive">Set to true to bring back a deleted hotel.</param>
public sealed record UpdateHotelRequest(
    string Name, string? Description, string Address, int CityId, int CategoryId, IReadOnlyList<int> AmenityIds,
    bool? IsActive)
    : IHotelFields;

public sealed class HotelListRequest : PagedRequest, IPriceRange
{
    /// <summary>Part of the hotel name.</summary>
    public string? Name { get; init; }
    public int? CityId { get; init; }
    public int? CategoryId { get; init; }

    /// <summary>Only hotels with a room at this price per night or more.</summary>
    public decimal? MinPrice { get; init; }

    /// <summary>Only hotels with a room at this price per night or less.</summary>
    public decimal? MaxPrice { get; init; }

    /// <summary>Only hotels with this average rating or better, from 1 to 5.</summary>
    public decimal? MinRating { get; init; }

    /// <summary>Also return deleted hotels. Ignored unless the caller is an admin.</summary>
    public bool IncludeInactive { get; init; }
}

public sealed class CreateHotelRequestValidator : AbstractValidator<CreateHotelRequest>
{
    public CreateHotelRequestValidator() => Include(new HotelFieldsValidator());
}

public sealed class UpdateHotelRequestValidator : AbstractValidator<UpdateHotelRequest>
{
    public UpdateHotelRequestValidator()
    {
        Include(new HotelFieldsValidator());
        RuleFor(r => r.IsActive).NotNull();
    }
}

public sealed class HotelFieldsValidator : AbstractValidator<IHotelFields>
{
    public HotelFieldsValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(150);
        RuleFor(r => r.Description).MaximumLength(2000);
        RuleFor(r => r.Address).NotEmpty().MaximumLength(300);
        RuleFor(r => r.CityId).GreaterThan(0);
        RuleFor(r => r.CategoryId).GreaterThan(0);
        RuleFor(r => r.AmenityIds).NotNull().Must(ids => ids is null || ids.Count <= 100)
            .WithMessage("A hotel can have at most 100 amenities");
    }
}

public sealed class HotelListRequestValidator : PagedRequestValidator<HotelListRequest>
{
    public HotelListRequestValidator()
    {
        Include(new PriceRangeValidator());
        RuleFor(r => r.Name).MaximumLength(150);
        RuleFor(r => r.MinRating).InclusiveBetween(1, 5);
    }
}
