using HotelBooking.Application.Common;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.API.Controllers;

[Authorize(Roles = Roles.Admin)]
public class RoomsController(IRoomService roomService) : ApiControllerBase
{
    private const string HotelRoomsRoute = "~/api/v{version:apiVersion}/hotels/{hotelId:int}/rooms";

    /// <summary>List rooms across all hotels, cheapest first.</summary>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<RoomSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List([FromQuery] RoomListRequest request, CancellationToken cancellationToken) =>
        Success(await roomService.ListAsync(request, cancellationToken), "Rooms retrieved successfully");

    /// <summary>List the rooms of one hotel, cheapest first.</summary>
    [AllowAnonymous]
    [HttpGet(HotelRoomsRoute)]
    [ProducesResponseType<ApiResponse<PagedResult<RoomSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListForHotel(
        int hotelId, [FromQuery] RoomFilter filter, CancellationToken cancellationToken) =>
        Success(await roomService.ListForHotelAsync(hotelId, filter, cancellationToken), "Rooms retrieved successfully");

    /// <summary>List rooms that are free for the whole stay, cheapest first.</summary>
    [AllowAnonymous]
    [HttpGet("availability")]
    [ProducesResponseType<ApiResponse<PagedResult<RoomSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ListAvailable(
        [FromQuery] RoomAvailabilityRequest request, CancellationToken cancellationToken) =>
        Success(await roomService.ListAvailableAsync(request, cancellationToken), "Available rooms retrieved successfully");

    /// <summary>Get one room with its amenities.</summary>
    [AllowAnonymous]
    [HttpGet("{id:int}")]
    [ProducesResponseType<ApiResponse<RoomDetails>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken) =>
        Success(await roomService.GetAsync(id, cancellationToken), "Room retrieved successfully");

    /// <summary>Add a room to a hotel (admin).</summary>
    [HttpPost(HotelRoomsRoute)]
    [ProducesResponseType<ApiResponse<RoomDetails>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        int hotelId, CreateRoomRequest request, CancellationToken cancellationToken)
    {
        var room = await roomService.CreateAsync(hotelId, request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = room.Id }, room, "Room created successfully");
    }

    /// <summary>Replace a room's details (admin).</summary>
    /// <remarks>A room can't be moved to another hotel.</remarks>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ApiResponse<RoomDetails>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int id, UpdateRoomRequest request, CancellationToken cancellationToken) =>
        Success(await roomService.UpdateAsync(id, request, cancellationToken), "Room updated successfully");

    /// <summary>Deactivate a room (admin).</summary>
    /// <remarks>The room is hidden, not erased. Not possible while it has current or upcoming bookings. Update it with isActive = true to bring it back.</remarks>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await roomService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
