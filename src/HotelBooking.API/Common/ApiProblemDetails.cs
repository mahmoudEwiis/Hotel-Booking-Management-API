using HotelBooking.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.API.Common;

/// <summary>Adds the API's own error fields (success, message, errors) to every ProblemDetails response.</summary>
public static class ApiProblemDetails
{
    private const string ErrorsKey = "errors";

    public static ProblemDetails Create(int status, string message, IReadOnlyList<ApiError>? errors = null) => new()
    {
        Status = status,
        Detail = message,
        Extensions = { [ErrorsKey] = errors ?? [] }
    };

    public static void Customize(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        problem.Extensions["success"] = false;
        problem.Extensions["message"] = problem.Detail ?? problem.Title;
        problem.Extensions.TryAdd(ErrorsKey, Array.Empty<ApiError>());
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    }
}
