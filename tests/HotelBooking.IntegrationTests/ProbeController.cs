using FluentValidation;
using HotelBooking.API.Controllers;
using HotelBooking.Application.Common;
using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.IntegrationTests;

/// <summary>Test-only endpoints that trigger each kind of response.</summary>
[AllowAnonymous]
public class ProbeController : ApiControllerBase
{
    [HttpGet("ok")]
    public IActionResult GetOk() => Success(new { Id = 1 }, "Probe retrieved successfully");

    [HttpGet("throw/{kind}")]
    public IActionResult Throw(string kind) => throw (kind switch
    {
        "unauthorized" => new UnauthorizedException("known message"),
        "forbidden" => new ForbiddenException("known message"),
        "not-found" => new NotFoundException("known message"),
        "conflict" => new ConflictException("known message"),
        "business-rule" => new BusinessRuleException("known message"),
        _ => new InvalidOperationException("secret detail")
    });

    [HttpPost("stay")]
    public IActionResult PostStay(StayRequest request) => Success(request, "Valid");
}

public class ProtectedProbeController : ApiControllerBase
{
    // Has no attribute on purpose: endpoints must be protected by default.
    [HttpGet("default")]
    public IActionResult GetDefault() => Success("ok", "Allowed");

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("admin")]
    public IActionResult GetAdmin() => Success("ok", "Allowed");
}

public record StayRequest(DateOnly CheckIn, DateOnly CheckOut);

public class StayRequestValidator : AbstractValidator<StayRequest>
{
    public StayRequestValidator() =>
        RuleFor(r => r.CheckOut).GreaterThan(r => r.CheckIn).WithMessage("Check-out must be after check-in");
}
