using FluentValidation;
using HotelBooking.API.Common;
using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.API.Middleware;

public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ToProblemDetails(exception);

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception");
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private static ProblemDetails ToProblemDetails(Exception exception) => exception switch
    {
        ValidationException ex => ApiProblemDetails.Create(
            StatusCodes.Status400BadRequest,
            "Validation failed",
            [.. ex.Errors.Select(e => new ApiError(e.PropertyName, e.ErrorMessage))]),
        BadHttpRequestException ex => ApiProblemDetails.Create(ex.StatusCode, "The request is not valid"),
        UnauthorizedException => ApiProblemDetails.Create(StatusCodes.Status401Unauthorized, exception.Message),
        ForbiddenException => ApiProblemDetails.Create(StatusCodes.Status403Forbidden, exception.Message),
        NotFoundException => ApiProblemDetails.Create(StatusCodes.Status404NotFound, exception.Message),
        ConflictException or InvalidStateException => ApiProblemDetails.Create(StatusCodes.Status409Conflict, exception.Message),
        BusinessRuleException => ApiProblemDetails.Create(
            StatusCodes.Status422UnprocessableEntity, exception.Message),
        _ => ApiProblemDetails.Create(
            StatusCodes.Status500InternalServerError, "An unexpected error occurred")
    };
}
