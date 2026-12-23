using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Domain.Entities;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Persistence.Repositories;

public sealed class HotelRepository(ApplicationDbContext db) : IHotelRepository
{
    public Task<PagedResult<HotelSummary>> ListAsync(
        HotelListRequest request, bool includeInactive, CancellationToken cancellationToken)
    {
        var query = db.Hotels.Where(h => includeInactive || h.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            var name = request.Name.Trim();
            query = query.Where(h => h.Name.Contains(name));
        }
        if (request.CityId is { } cityId)
        {
            query = query.Where(h => h.CityId == cityId);
        }
        if (request.CategoryId is { } categoryId)
        {
            query = query.Where(h => h.CategoryId == categoryId);
        }
        if (request.MinPrice is not null || request.MaxPrice is not null)
        {
            // One room has to match both limits; a cheap room and an expensive one don't add up to a match.
            query = query.Where(h => h.Rooms.Any(r => r.IsActive &&
                (request.MinPrice == null || r.PricePerNight >= request.MinPrice) &&
                (request.MaxPrice == null || r.PricePerNight <= request.MaxPrice)));
        }

        return query
            .OrderBy(h => h.Name).ThenBy(h => h.Id)
            .ProjectToType<HotelSummary>()
            .ToPagedResultAsync(request, cancellationToken);
    }

    public Task<HotelDetails?> GetDetailsAsync(int id, bool includeInactive, CancellationToken cancellationToken) =>
        db.Hotels
            .Where(h => h.Id == id && (includeInactive || h.IsActive))
            .ProjectToType<HotelDetails>()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> ExistsAsync(int id, bool includeInactive, CancellationToken cancellationToken) =>
        db.Hotels.AnyAsync(h => h.Id == id && (includeInactive || h.IsActive), cancellationToken);

    public Task<Hotel?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Hotels.Include(h => h.Amenities).SingleOrDefaultAsync(h => h.Id == id, cancellationToken);

    public void Add(Hotel hotel) => db.Hotels.Add(hotel);
}
