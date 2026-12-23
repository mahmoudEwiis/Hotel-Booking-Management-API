using HotelBooking.Application.Bookings;
using HotelBooking.Application.Common;
using HotelBooking.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.API.Controllers;

[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public class BookingsController(IBookingService bookingService) : ApiControllerBase
{
    /// <summary>List the signed-in user's bookings, newest first.</summary>
    [HttpGet("my-bookings")]
    [ProducesResponseType<ApiResponse<PagedResult<BookingDto>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListMine(
        [FromQuery] MyBookingsRequest request, CancellationToken cancellationToken) =>
        Success(await bookingService.ListMineAsync(request, cancellationToken), "Bookings retrieved successfully");

    /// <summary>List all bookings, newest first (admin).</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<BookingDto>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] BookingListRequest request, CancellationToken cancellationToken) =>
        Success(await bookingService.ListAsync(request, cancellationToken), "Bookings retrieved successfully");

    /// <summary>Get one booking (its owner or an admin).</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ApiResponse<BookingDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken) =>
        Success(await bookingService.GetAsync(id, cancellationToken), "Booking retrieved successfully");

    /// <summary>Book a room.</summary>
    /// <remarks>
    /// The server calculates the price. The booking starts as Pending and holds the room until expiresAt.
    /// </remarks>
    [HttpPost]
    [ProducesResponseType<ApiResponse<BookingDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(CreateBookingRequest request, CancellationToken cancellationToken)
    {
        var booking = await bookingService.CreateAsync(request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = booking.Id }, booking, "Booking created successfully");
    }

    /// <summary>Change a booking's dates or number of guests (admin).</summary>
    /// <remarks>The price per night stays as it was when the room was booked. Not possible with an active payment.</remarks>
    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    [ProducesResponseType<ApiResponse<BookingDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(
        int id, UpdateBookingRequest request, CancellationToken cancellationToken) =>
        Success(await bookingService.UpdateAsync(id, request, cancellationToken), "Booking updated successfully");

    /// <summary>Confirm a pending booking (admin).</summary>
    /// <remarks>The booking needs a paid payment, or a cash payment that is collected at the hotel.</remarks>
    [Authorize(Roles = Roles.Admin)]
    [HttpPatch("{id:int}/confirm")]
    [ProducesResponseType<ApiResponse<BookingDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Confirm(int id, CancellationToken cancellationToken) =>
        Success(await bookingService.ConfirmAsync(id, cancellationToken), "Booking confirmed successfully");

    /// <summary>Complete a confirmed booking on or after its check-out date (admin).</summary>
    /// <remarks>The booking must be paid.</remarks>
    [Authorize(Roles = Roles.Admin)]
    [HttpPatch("{id:int}/complete")]
    [ProducesResponseType<ApiResponse<BookingDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Complete(int id, CancellationToken cancellationToken) =>
        Success(await bookingService.CompleteAsync(id, cancellationToken), "Booking completed successfully");

    /// <summary>Cancel a booking (its owner or an admin).</summary>
    /// <remarks>Customers can cancel until the day before check-in. A paid booking is refunded.</remarks>
    [HttpPatch("{id:int}/cancel")]
    [ProducesResponseType<ApiResponse<BookingDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken) =>
        Success(await bookingService.CancelAsync(id, cancellationToken), "Booking cancelled successfully");
}
