using HotelBooking.Application.Common;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.API.Controllers;

[Authorize(Roles = Roles.Admin)]
public class HotelsController(IHotelService hotelService) : ApiControllerBase
{
    /// <summary>List hotels, filtered by name, city, category, room price and rating.</summary>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<HotelSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List([FromQuery] HotelListRequest request, CancellationToken cancellationToken) =>
        Success(await hotelService.ListAsync(request, cancellationToken), "Hotels retrieved successfully");

    /// <summary>Find hotels with a matching room, optionally one that is free for a whole stay.</summary>
    [AllowAnonymous]
    [HttpGet("search")]
    [ProducesResponseType<ApiResponse<PagedResult<HotelSearchResult>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Search(
        [FromQuery] HotelSearchRequest request, CancellationToken cancellationToken) =>
        Success(await hotelService.SearchAsync(request, cancellationToken), "Hotels retrieved successfully");

    /// <summary>Get one hotel with its amenities.</summary>
    [AllowAnonymous]
    [HttpGet("{id:int}")]
    [ProducesResponseType<ApiResponse<HotelDetails>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken) =>
        Success(await hotelService.GetAsync(id, cancellationToken), "Hotel retrieved successfully");

    /// <summary>Add a hotel (admin).</summary>
    [HttpPost]
    [ProducesResponseType<ApiResponse<HotelDetails>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateHotelRequest request, CancellationToken cancellationToken)
    {
        var hotel = await hotelService.CreateAsync(request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = hotel.Id }, hotel, "Hotel created successfully");
    }

    /// <summary>Replace a hotel's details (admin).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ApiResponse<HotelDetails>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int id, UpdateHotelRequest request, CancellationToken cancellationToken) =>
        Success(await hotelService.UpdateAsync(id, request, cancellationToken), "Hotel updated successfully");

    /// <summary>Deactivate a hotel (admin).</summary>
    /// <remarks>The hotel is hidden, not erased. Not possible while it has current or upcoming bookings. Update it with isActive = true to bring it back.</remarks>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await hotelService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
