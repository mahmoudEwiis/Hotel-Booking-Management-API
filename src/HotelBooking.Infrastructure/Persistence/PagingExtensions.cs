using HotelBooking.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Persistence;

internal static class PagingExtensions
{
    /// <summary>The query must already have an order that ends with a unique column.</summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, PagedRequest request, CancellationToken cancellationToken)
    {
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<T>(items, request.Page, request.PageSize, totalCount);
    }
}
