using HotelBooking.Application.Common;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.API.Controllers;

public class ReviewsController(IReviewService reviewService) : ApiControllerBase
{
    /// <summary>List a hotel's reviews, newest first.</summary>
    [AllowAnonymous]
    [HttpGet("/api/v{version:apiVersion}/hotels/{hotelId:int}/reviews")]
    [ProducesResponseType<ApiResponse<PagedResult<HotelReview>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListForHotel(
        int hotelId, [FromQuery] HotelReviewsRequest request, CancellationToken cancellationToken) =>
        Success(await reviewService.ListForHotelAsync(hotelId, request, cancellationToken),
            "Reviews retrieved successfully");

    /// <summary>List all reviews, newest first (admin).</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<ReviewDetails>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] ReviewListRequest request, CancellationToken cancellationToken) =>
        Success(await reviewService.ListAsync(request, cancellationToken), "Reviews retrieved successfully");

    /// <summary>Review the hotel of one of your completed bookings.</summary>
    /// <remarks>One review per booking, with a rating from 1 to 5.</remarks>
    [HttpPost]
    [ProducesResponseType<ApiResponse<ReviewDetails>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateReviewRequest request, CancellationToken cancellationToken)
    {
        var review = await reviewService.CreateAsync(request, cancellationToken);
        return CreatedResponse(
            nameof(ListForHotel), new { hotelId = review.HotelId }, review, "Review created successfully");
    }

    /// <summary>Edit your own review.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ApiResponse<ReviewDetails>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        int id, UpdateReviewRequest request, CancellationToken cancellationToken) =>
        Success(await reviewService.UpdateAsync(id, request, cancellationToken), "Review updated successfully");

    /// <summary>Delete a review (its author or an admin).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await reviewService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
