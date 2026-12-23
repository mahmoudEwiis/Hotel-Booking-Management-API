using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Infrastructure.Identity;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace HotelBooking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class FoundationTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_check_reaches_the_database()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Success_uses_the_envelope()
    {
        var body = await _client.GetFromJsonAsync<JsonElement>("/api/v1/probe/ok");

        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.Equal("Probe retrieved successfully", body.GetProperty("message").GetString());
        Assert.Equal(1, body.GetProperty("data").GetProperty("id").GetInt32());
    }

    [Theory]
    [InlineData("unauthorized", 401)]
    [InlineData("forbidden", 403)]
    [InlineData("not-found", 404)]
    [InlineData("conflict", 409)]
    [InlineData("business-rule", 422)]
    public async Task Expected_exceptions_map_to_their_status(string kind, int status)
    {
        var response = await _client.GetAsync($"/api/v1/probe/throw/{kind}");

        await AssertErrorAsync(response, status, "known message");
    }

    [Fact]
    public async Task Unexpected_exception_hides_its_details()
    {
        var response = await _client.GetAsync("/api/v1/probe/throw/unexpected");

        await AssertErrorAsync(response, 500, "An unexpected error occurred");
        Assert.DoesNotContain("secret detail", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unknown_route_uses_the_error_format()
    {
        await AssertErrorAsync(await _client.GetAsync("/api/v1/nothing-here"), 404, "Not Found");
    }

    [Fact]
    public async Task Validator_failure_lists_the_field()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/probe/stay",
            new { checkIn = "2027-01-13", checkOut = "2027-01-10" });

        var body = await AssertErrorAsync(response, 400, "Validation failed");
        var error = Assert.Single(body.GetProperty("errors").EnumerateArray());
        Assert.Equal("CheckOut", error.GetProperty("field").GetString());
        Assert.Equal("Check-out must be after check-in", error.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Malformed_json_does_not_leak_type_names()
    {
        var response = await _client.PostAsync("/api/v1/probe/stay",
            new StringContent("""{"checkIn":"not a date"}""", Encoding.UTF8, "application/json"));

        var body = await AssertErrorAsync(response, 400, "Validation failed");
        Assert.NotEmpty(body.GetProperty("errors").EnumerateArray());
        Assert.DoesNotContain("System.", body.GetRawText());
    }

    [Fact]
    public async Task Swagger_document_is_versioned()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");

        Assert.True(document.GetProperty("paths").TryGetProperty("/api/v1/Probe/ok", out _));
    }

    [Fact]
    public async Task Duplicate_email_is_rejected_by_the_database()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Users.Add(NewUser("first"));
        db.Users.Add(NewUser("second"));

        await Assert.ThrowsAsync<ConflictException>(() => db.SaveChangesAsync());

        static ApplicationUser NewUser(string name) => new()
        {
            FullName = name,
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            Email = "same@example.com",
            NormalizedEmail = "SAME@EXAMPLE.COM"
        };
    }

    private static async Task<JsonElement> AssertErrorAsync(HttpResponseMessage response, int status, string message)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Equal(message, body.GetProperty("message").GetString());
        Assert.Equal(JsonValueKind.Array, body.GetProperty("errors").ValueKind);
        return body;
    }
}
