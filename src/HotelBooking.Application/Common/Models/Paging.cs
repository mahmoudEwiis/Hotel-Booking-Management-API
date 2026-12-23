using FluentValidation;

namespace HotelBooking.Application.Common.Models;

public abstract class PagedRequest
{
    public const int MaxPageSize = 50;

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

public abstract class PagedRequestValidator<T> : AbstractValidator<T> where T : PagedRequest
{
    protected PagedRequestValidator()
    {
        RuleFor(r => r.Page).InclusiveBetween(1, 100_000);
        RuleFor(r => r.PageSize).InclusiveBetween(1, PagedRequest.MaxPageSize);
    }
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
