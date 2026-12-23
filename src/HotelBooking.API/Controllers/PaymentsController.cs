using HotelBooking.Application.Common;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.API.Controllers;

[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public class PaymentsController(IPaymentService paymentService) : ApiControllerBase
{
    /// <summary>Pay for one of your bookings (simulated).</summary>
    /// <remarks>
    /// The amount is the booking's total. The payment starts as Pending until an admin marks it Paid or Failed, and
    /// the booking doesn't expire while it waits.
    /// </remarks>
    [HttpPost]
    [ProducesResponseType<ApiResponse<PaymentDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = await paymentService.CreateAsync(request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = payment.Id }, payment, "Payment created successfully");
    }

    /// <summary>List the signed-in user's payments, newest first.</summary>
    [HttpGet("my-payments")]
    [ProducesResponseType<ApiResponse<PagedResult<PaymentDto>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListMine(
        [FromQuery] PaymentListRequest request, CancellationToken cancellationToken) =>
        Success(await paymentService.ListMineAsync(request, cancellationToken), "Payments retrieved successfully");

    /// <summary>Get one payment (the booking's owner or an admin).</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ApiResponse<PaymentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken) =>
        Success(await paymentService.GetAsync(id, cancellationToken), "Payment retrieved successfully");

    /// <summary>Mark a pending payment as Paid or Failed (admin).</summary>
    /// <remarks>Refunds happen by cancelling the booking.</remarks>
    [Authorize(Roles = Roles.Admin)]
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType<ApiResponse<PaymentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateStatus(
        int id, UpdatePaymentStatusRequest request, CancellationToken cancellationToken) =>
        Success(await paymentService.SettleAsync(id, request.Status, cancellationToken), "Payment updated successfully");
}
