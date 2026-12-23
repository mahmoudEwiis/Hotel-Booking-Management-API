using System.Text.Json;
using HotelBooking.Application.Auth;
using HotelBooking.Application.Bookings;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Lookups;
using HotelBooking.Application.Payments;
using HotelBooking.Application.Reviews;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace HotelBooking.API.Swagger;

/// <summary>Fills Swagger's "Try it out" boxes with requests that pass validation.</summary>
public sealed class RequestExamples(IOptions<JsonOptions> json) : ISchemaFilter
{
    private const string Email = "customer@example.com";
    private const string Password = "Passw0rd!";

    /// <summary>One example per request body. Built on demand, so the dates are always in the future.</summary>
    public static IReadOnlyDictionary<Type, object> All()
    {
        var checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);

        return new object[]
        {
            new RegisterRequest("Nour Adel", Email, Password, "+201000000000"),
            new LoginRequest(Email, Password),
            new RefreshTokenRequest("the refreshToken from the login response"),
            new UpdateProfileRequest("Nour Adel", "+201000000000"),
            new LookupRequest("Luxor"),
            new CreateHotelRequest("Grand Hotel", "A quiet hotel by the river.", "1 Corniche Street", 1, 3, [1, 2]),
            new UpdateHotelRequest(
                "Grand Hotel", "A quiet hotel by the river.", "1 Corniche Street", 1, 3, [1, 2, 3], true),
            new CreateRoomRequest("201", 2, 2, 100, "Double room with a river view.", [1]),
            new UpdateRoomRequest("201", 2, 2, 120, "Double room with a river view.", [1], true),
            new CreateBookingRequest(1, checkIn, checkIn.AddDays(3), 2),
            new UpdateBookingRequest(checkIn, checkIn.AddDays(4), 2),
            new CreatePaymentRequest(1, PaymentMethod.Card),
            new UpdatePaymentStatusRequest(PaymentStatus.Paid),
            new CreateReviewRequest(1, 5, "Clean room and friendly staff."),
            new UpdateReviewRequest(4, "Clean room, slow breakfast.")
        }.ToDictionary(example => example.GetType());
    }

    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema is OpenApiSchema target && All().TryGetValue(context.Type, out var example))
        {
            target.Example = JsonSerializer.SerializeToNode(example, context.Type, json.Value.JsonSerializerOptions);
        }
    }
}
