using System.Text.Json.Serialization;
using Asp.Versioning;
using FluentValidation;
using FluentValidation.Results;
using HotelBooking.API.Common;
using HotelBooking.API.Middleware;
using HotelBooking.API.Swagger;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace HotelBooking.API;

public static class DependencyInjection
{
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = ApiProblemDetails.Customize);
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services
            .AddControllers(options =>
            {
                options.Filters.Add<ValidationFilter>();
                // FluentValidation owns "required" rules, so the two don't report the same field twice.
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            })
            // Keep .NET type names out of the error returned for malformed JSON.
            .AddJsonOptions(options =>
            {
                options.AllowInputFormatterExceptionMessages = false;
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            })
            .ConfigureApiBehaviorOptions(options =>
                options.InvalidModelStateResponseFactory = ThrowValidationException);

        services.AddRouting(options => options.LowercaseUrls = true);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddJwtAuthentication();
        services.AddAuthRateLimiting();

        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

        services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();
        services.AddSwaggerGen();

        services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>();

        return services;
    }

    /// <summary>Sends model binding errors through the same path as FluentValidation errors.</summary>
    private static IActionResult ThrowValidationException(ActionContext context) =>
        throw new ValidationException(context.ModelState.SelectMany(entry =>
            entry.Value!.Errors.Select(error => new ValidationFailure(entry.Key, error.ErrorMessage))));
}
