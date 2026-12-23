using Asp.Versioning.ApiExplorer;
using HotelBooking.Application.Common.Models;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace HotelBooking.API.Swagger;

public sealed class ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider)
    : IConfigureOptions<SwaggerGenOptions>
{
    public void Configure(SwaggerGenOptions options)
    {
        foreach (var description in provider.ApiVersionDescriptions)
        {
            options.SwaggerDoc(description.GroupName, new OpenApiInfo
            {
                Title = "Hotel Booking API",
                Version = description.ApiVersion.ToString(),
                Description = "Manage hotels, rooms, bookings, payments and reviews."
            });
        }

        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste the accessToken returned by the login endpoint."
        });
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });

        options.SchemaFilter<RequestExamples>();

        // The controllers are in this assembly; the requests and responses are in the application layer.
        foreach (var assembly in new[] { typeof(ConfigureSwaggerOptions).Assembly, typeof(ApiResponse).Assembly })
        {
            options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, $"{assembly.GetName().Name}.xml"));
        }
    }
}
