using FluentValidation;

namespace HotelBooking.Application.Common.Models;

public interface IPriceRange
{
    decimal? MinPrice { get; }
    decimal? MaxPrice { get; }
}

public sealed class PriceRangeValidator : AbstractValidator<IPriceRange>
{
    public PriceRangeValidator()
    {
        RuleFor(r => r.MinPrice).GreaterThanOrEqualTo(0);
        RuleFor(r => r.MaxPrice).GreaterThanOrEqualTo(0);
        RuleFor(r => r.MaxPrice).GreaterThanOrEqualTo(r => r.MinPrice)
            .When(r => r.MinPrice is not null)
            .WithMessage("Maximum price must not be less than minimum price");
    }
}
