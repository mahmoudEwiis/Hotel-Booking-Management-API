using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Lookups;
using HotelBooking.Domain.Entities;

namespace HotelBooking.Application.Hotels;

public interface IHotelService
{
    Task<PagedResult<HotelSummary>> ListAsync(HotelListRequest request, CancellationToken cancellationToken);
    Task<HotelDetails> GetAsync(int id, CancellationToken cancellationToken);
    Task<HotelDetails> CreateAsync(CreateHotelRequest request, CancellationToken cancellationToken);
    Task<HotelDetails> UpdateAsync(int id, UpdateHotelRequest request, CancellationToken cancellationToken);

    /// <summary>Deactivates the hotel. Its row stays because old bookings refer to it.</summary>
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}

public sealed class HotelService(
    IHotelRepository hotels,
    ILookupRepository lookups,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock) : IHotelService
{
    public Task<PagedResult<HotelSummary>> ListAsync(HotelListRequest request, CancellationToken cancellationToken) =>
        hotels.ListAsync(request, request.IncludeInactive && currentUser.IsAdmin, cancellationToken);

    public async Task<HotelDetails> GetAsync(int id, CancellationToken cancellationToken) =>
        await hotels.GetDetailsAsync(id, currentUser.IsAdmin, cancellationToken) ?? throw HotelNotFound();

    public async Task<HotelDetails> CreateAsync(CreateHotelRequest request, CancellationToken cancellationToken)
    {
        var hotel = new Hotel { Name = "", Address = "", CreatedAt = clock.GetUtcNow() };
        await ApplyAsync(hotel, request, cancellationToken);
        hotels.Add(hotel);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetAsync(hotel.Id, cancellationToken);
    }

    public async Task<HotelDetails> UpdateAsync(
        int id, UpdateHotelRequest request, CancellationToken cancellationToken)
    {
        var hotel = await FindAsync(id, cancellationToken);
        await ApplyAsync(hotel, request, cancellationToken);
        hotel.IsActive = request.IsActive!.Value;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var hotel = await FindAsync(id, cancellationToken);
        hotel.IsActive = false;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task ApplyAsync(Hotel hotel, IHotelFields fields, CancellationToken cancellationToken)
    {
        var references = new ReferenceChecker(lookups);
        await references.RequireAsync<City>(fields.CityId, nameof(fields.CityId), "City", cancellationToken);
        await references.RequireAsync<HotelCategory>(
            fields.CategoryId, nameof(fields.CategoryId), "Hotel category", cancellationToken);
        var amenities = await references.RequireManyAsync<Amenity>(
            fields.AmenityIds, nameof(fields.AmenityIds), "Amenities", cancellationToken);
        references.ThrowIfInvalid();

        hotel.Name = fields.Name.Trim();
        hotel.Description = fields.Description?.Trim();
        hotel.Address = fields.Address.Trim();
        hotel.CityId = fields.CityId;
        hotel.CategoryId = fields.CategoryId;
        hotel.Amenities.ReplaceWith(amenities);
    }

    private async Task<Hotel> FindAsync(int id, CancellationToken cancellationToken) =>
        await hotels.FindAsync(id, cancellationToken) ?? throw HotelNotFound();

    private static NotFoundException HotelNotFound() => new("Hotel not found");
}
