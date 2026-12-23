using HotelBooking.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.API.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected OkObjectResult Success<T>(T data, string message) => Ok(ApiResponse.Ok(data, message));

    protected CreatedAtActionResult CreatedResponse<T>(string actionName, object routeValues, T data, string message) =>
        CreatedAtAction(actionName, routeValues, ApiResponse.Ok(data, message));
}
