using HotelBooking.Application.Common.Mappings;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Domain.Common;
using HotelBooking.Domain.Entities;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Persistence.Repositories;

public sealed class HotelRepository(ApplicationDbContext db) : IHotelRepository
{
    public Task<PagedResult<HotelSummary>> ListAsync(
        HotelListRequest request, bool includeInactive, CancellationToken cancellationToken)
    {
        var query = Filter(
            db.Hotels.Where(h => includeInactive || h.IsActive),
            request.Name, request.CityId, request.CategoryId, request.MinRating);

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

    public Task<PagedResult<HotelSearchResult>> SearchAsync(
        HotelSearchRequest request, StayPeriod? stay, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rooms = db.Rooms
            .Where(r => r.IsActive)
            .Matching(request.Guests, request.MinPrice, request.MaxPrice)
            .AvailableFor(db, stay, now);

        var hotels = Filter(
                db.Hotels.Where(h => h.IsActive),
                request.Name, request.CityId, request.CategoryId, request.MinRating)
            .Where(h => rooms.Any(r => r.HotelId == h.Id));

        var ordered = request.SortBy switch
        {
            HotelSort.Price => hotels
                .OrderBy(h => rooms.Where(r => r.HotelId == h.Id).Min(r => r.PricePerNight))
                .ThenBy(h => h.Id),
            HotelSort.Rating => hotels
                .OrderByDescending(MappingConfig.AverageRating)
                .ThenBy(h => h.Id),
            _ => hotels.OrderBy(h => h.Name).ThenBy(h => h.Id)
        };

        return ordered
            .Select(h => new HotelSearchResult(
                h.Id,
                h.Name,
                h.Address,
                h.City.Name,
                h.Category.Name,
                rooms.Where(r => r.HotelId == h.Id).Min(r => r.PricePerNight),
                rooms.Count(r => r.HotelId == h.Id),
                h.Reviews.Any() ? Math.Round(h.Reviews.Average(r => (decimal)r.Rating), 1) : null,
                h.Reviews.Count))
            .ToPagedResultAsync(request, cancellationToken);
    }

    // REPEATABLEREAD keeps a shared lock until the transaction ends, even with READ_COMMITTED_SNAPSHOT on.
    public async Task<bool> LockIfActiveAsync(int id, CancellationToken cancellationToken) =>
        (await db.Hotels
            .FromSql($"SELECT * FROM Hotels WITH (REPEATABLEREAD, ROWLOCK) WHERE Id = {id}")
            .AsNoTracking()
            .ToListAsync(cancellationToken))
        .Any(h => h.IsActive);

    public Task LockForChangeAsync(int id, CancellationToken cancellationToken) =>
        db.Hotels
            .FromSql($"SELECT * FROM Hotels WITH (XLOCK, ROWLOCK) WHERE Id = {id}")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

    public void Add(Hotel hotel) => db.Hotels.Add(hotel);

    private static IQueryable<Hotel> Filter(
        IQueryable<Hotel> query, string? name, int? cityId, int? categoryId, decimal? minRating)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            name = name.Trim();
            query = query.Where(h => h.Name.Contains(name));
        }
        if (cityId is not null)
        {
            query = query.Where(h => h.CityId == cityId);
        }
        if (categoryId is not null)
        {
            query = query.Where(h => h.CategoryId == categoryId);
        }
        if (minRating is not null)
        {
            // Compares the rounded average, which is the one that clients see.
            query = query.Where(h =>
                h.Reviews.Any() && Math.Round(h.Reviews.Average(r => (decimal)r.Rating), 1) >= minRating);
        }
        return query;
    }
}
