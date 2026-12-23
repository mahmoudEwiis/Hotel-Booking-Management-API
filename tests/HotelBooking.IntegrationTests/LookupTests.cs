using System.Net;
using System.Net.Http.Json;
using HotelBooking.Application.Lookups;

namespace HotelBooking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class LookupTests(ApiFactory factory)
{
    private readonly HttpClient _anonymous = factory.CreateClient();

    [Theory]
    [InlineData("cities", "Cairo")]
    [InlineData("hotel-categories", "5 Stars")]
    [InlineData("room-types", "Suite")]
    [InlineData("amenities", "WiFi")]
    [InlineData("booking-statuses", "Confirmed")]
    [InlineData("payment-methods", "Bank Transfer")]
    [InlineData("payment-statuses", "Refunded")]
    public async Task Everyone_can_list_seeded_values(string lookup, string expected)
    {
        var values = await (await _anonymous.GetAsync($"/api/v1/lookups/{lookup}")).ReadDataAsync<List<LookupDto>>();

        Assert.Contains(values, value => value.Name == expected);
    }

    [Theory]
    [InlineData("cities")]
    [InlineData("hotel-categories")]
    [InlineData("room-types")]
    [InlineData("amenities")]
    public async Task Admin_can_create_rename_and_delete(string lookup)
    {
        var admin = await factory.CreateAdminClientAsync();
        var url = $"/api/v1/lookups/{lookup}";

        var created = await admin.PostAsJsonAsync(url, new LookupRequest($"  {Unique()}  "));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var value = await created.ReadDataAsync<LookupDto>();
        Assert.Equal(value.Name.Trim(), value.Name);

        var newName = Unique();
        var renamed = await admin.PutAsJsonAsync($"{url}/{value.Id}", new LookupRequest(newName));
        Assert.Equal(newName, (await renamed.ReadDataAsync<LookupDto>()).Name);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{url}/{value.Id}")).StatusCode);
        await (await admin.DeleteAsync($"{url}/{value.Id}")).AssertErrorAsync(404, "Record not found");
    }

    [Fact]
    public async Task Only_admins_can_change_lookups()
    {
        var customer = await factory.CreateCustomerClientAsync();
        var request = new LookupRequest(Unique());

        await (await _anonymous.PostAsJsonAsync("/api/v1/lookups/cities", request)).AssertErrorAsync(401, "Unauthorized");
        await (await customer.PostAsJsonAsync("/api/v1/lookups/cities", request)).AssertErrorAsync(403, "Forbidden");
        await (await customer.PutAsJsonAsync("/api/v1/lookups/cities/1", request)).AssertErrorAsync(403, "Forbidden");
        await (await customer.DeleteAsync("/api/v1/lookups/cities/1")).AssertErrorAsync(403, "Forbidden");
    }

    [Fact]
    public async Task Status_lookups_are_read_only()
    {
        var admin = await factory.CreateAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/v1/lookups/booking-statuses", new LookupRequest("New"));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task Duplicate_or_empty_name_is_rejected()
    {
        var admin = await factory.CreateAdminClientAsync();

        await (await admin.PostAsJsonAsync("/api/v1/lookups/cities", new LookupRequest("cairo")))
            .AssertErrorAsync(409, "A record with the same unique values already exists");
        await (await admin.PostAsJsonAsync("/api/v1/lookups/cities", new { }))
            .AssertErrorAsync(400, "Validation failed");
    }

    private static string Unique() => Guid.NewGuid().ToString("N");
}
