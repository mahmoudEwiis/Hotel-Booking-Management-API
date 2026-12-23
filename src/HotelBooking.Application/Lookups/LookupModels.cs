using FluentValidation;

namespace HotelBooking.Application.Lookups;

public sealed record LookupDto(int Id, string Name);

public sealed record LookupRequest(string Name);

public sealed class LookupRequestValidator : AbstractValidator<LookupRequest>
{
    public LookupRequestValidator() => RuleFor(r => r.Name).NotEmpty().MaximumLength(100);
}
