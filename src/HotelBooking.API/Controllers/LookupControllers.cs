using HotelBooking.Application.Common;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Lookups;
using HotelBooking.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.API.Controllers;

public abstract class LookupControllerBase<T>(ILookupService lookupService) : ApiControllerBase
    where T : LookupEntity
{
    protected ILookupService LookupService { get; } = lookupService;

    /// <summary>List all values.</summary>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<LookupDto>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Success(await LookupService.ListAsync<T>(cancellationToken), "Values retrieved successfully");
}

[Authorize(Roles = Roles.Admin)]
public abstract class ManagedLookupControllerBase<T>(ILookupService lookupService)
    : LookupControllerBase<T>(lookupService) where T : LookupEntity
{
    protected abstract T NewLookup(string name);

    /// <summary>Add a value (admin).</summary>
    [HttpPost]
    [ProducesResponseType<ApiResponse<LookupDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(LookupRequest request, CancellationToken cancellationToken)
    {
        var lookup = await LookupService.CreateAsync(NewLookup(request.Name), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(lookup, "Value created successfully"));
    }

    /// <summary>Rename a value (admin).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ApiResponse<LookupDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Rename(int id, LookupRequest request, CancellationToken cancellationToken) =>
        Success(await LookupService.RenameAsync<T>(id, request.Name, cancellationToken), "Value updated successfully");

    /// <summary>Delete a value that nothing uses (admin).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await LookupService.DeleteAsync<T>(id, cancellationToken);
        return NoContent();
    }
}

[Route("api/v{version:apiVersion}/lookups/cities")]
public class CitiesController(ILookupService lookupService) : ManagedLookupControllerBase<City>(lookupService)
{
    protected override City NewLookup(string name) => new() { Name = name };
}

[Route("api/v{version:apiVersion}/lookups/hotel-categories")]
public class HotelCategoriesController(ILookupService lookupService)
    : ManagedLookupControllerBase<HotelCategory>(lookupService)
{
    protected override HotelCategory NewLookup(string name) => new() { Name = name };
}

[Route("api/v{version:apiVersion}/lookups/room-types")]
public class RoomTypesController(ILookupService lookupService) : ManagedLookupControllerBase<RoomType>(lookupService)
{
    protected override RoomType NewLookup(string name) => new() { Name = name };
}

[Route("api/v{version:apiVersion}/lookups/amenities")]
public class AmenitiesController(ILookupService lookupService) : ManagedLookupControllerBase<Amenity>(lookupService)
{
    protected override Amenity NewLookup(string name) => new() { Name = name };
}

[Route("api/v{version:apiVersion}/lookups/booking-statuses")]
public class BookingStatusesController(ILookupService lookupService)
    : LookupControllerBase<BookingStatusLookup>(lookupService);

[Route("api/v{version:apiVersion}/lookups/payment-methods")]
public class PaymentMethodsController(ILookupService lookupService)
    : LookupControllerBase<PaymentMethodLookup>(lookupService);

[Route("api/v{version:apiVersion}/lookups/payment-statuses")]
public class PaymentStatusesController(ILookupService lookupService)
    : LookupControllerBase<PaymentStatusLookup>(lookupService);
