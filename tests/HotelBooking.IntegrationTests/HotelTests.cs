using System.Net;
using System.Net.Http.Json;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Lookups;

namespace HotelBooking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class HotelTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Url = "/api/v1/hotels";
    private const int Cairo = 1, Giza = 2, ThreeStars = 1, FiveStars = 3, WiFi = 1, Pool = 2, Gym = 4;

    private readonly HttpClient _anonymous = factory.CreateClient();
    private HttpClient _admin = null!;

    public async Task InitializeAsync() => _admin = await factory.CreateAdminClientAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Admin_creates_a_hotel_that_everyone_can_read()
    {
        var response = await _admin.PostAsJsonAsync(Url, NewHotel(amenityIds: [WiFi, Pool, Pool]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadDataAsync<HotelDetails>();
        var read = await (await _anonymous.GetAsync(response.Headers.Location)).ReadDataAsync<HotelDetails>();
        Assert.Equal(created.Id, read.Id);
        Assert.Equal("Cairo", read.City.Name);
        Assert.Equal("5 Stars", read.Category.Name);
        Assert.Equal([WiFi, Pool], read.Amenities.Select(a => a.Id).Order());
        Assert.True(read.IsActive);
    }

    [Fact]
    public async Task Only_admins_can_change_hotels()
    {
        var customer = await factory.CreateCustomerClientAsync();
        var hotel = await CreateAsync(NewHotel());

        await (await _anonymous.PostAsJsonAsync(Url, NewHotel())).AssertErrorAsync(401, "Unauthorized");
        await (await customer.PostAsJsonAsync(Url, NewHotel())).AssertErrorAsync(403, "Forbidden");
        await (await customer.PutAsJsonAsync($"{Url}/{hotel.Id}", Edit(hotel))).AssertErrorAsync(403, "Forbidden");
        await (await customer.DeleteAsync($"{Url}/{hotel.Id}")).AssertErrorAsync(403, "Forbidden");
    }

    [Fact]
    public async Task Name_is_unique_within_a_city_only()
    {
        var request = NewHotel();
        await CreateAsync(request);

        await (await _admin.PostAsJsonAsync(Url, request))
            .AssertErrorAsync(409, "A record with the same unique values already exists");
        await CreateAsync(request with { CityId = Giza });
    }

    [Fact]
    public async Task Unknown_references_are_reported_per_field()
    {
        var response = await _admin.PostAsJsonAsync(
            Url, NewHotel() with { CityId = 9999, CategoryId = 9999, AmenityIds = [WiFi, 9999] });

        var body = await response.AssertErrorAsync(400, "Validation failed");
        Assert.Equal(["AmenityIds", "CategoryId", "CityId"],
            body.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).Order());
    }

    [Fact]
    public async Task Update_replaces_details_and_amenities()
    {
        var hotel = await CreateAsync(NewHotel(amenityIds: [WiFi, Pool]));

        var response = await _admin.PutAsJsonAsync($"{Url}/{hotel.Id}",
            Edit(hotel) with { Name = hotel.Name + " II", CategoryId = ThreeStars, AmenityIds = [Pool, Gym] });

        var updated = await response.ReadDataAsync<HotelDetails>();
        Assert.Equal(hotel.Name + " II", updated.Name);
        Assert.Equal("3 Stars", updated.Category.Name);
        Assert.Equal([Pool, Gym], updated.Amenities.Select(a => a.Id).Order());
    }

    [Fact]
    public async Task Update_without_isActive_is_rejected()
    {
        var hotel = await CreateAsync(NewHotel());

        var body = await (await _admin.PutAsJsonAsync($"{Url}/{hotel.Id}", Edit(hotel) with { IsActive = null }))
            .AssertErrorAsync(400, "Validation failed");

        Assert.Equal("IsActive", Assert.Single(body.GetProperty("errors").EnumerateArray())
            .GetProperty("field").GetString());
    }

    [Fact]
    public async Task Deleted_hotel_is_visible_to_admins_only_and_can_be_restored()
    {
        var hotel = await CreateAsync(NewHotel());
        var url = $"{Url}/{hotel.Id}";
        var list = $"{Url}?includeInactive=true&name={hotel.Name}";

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(url)).StatusCode);

        await (await _anonymous.GetAsync(url)).AssertErrorAsync(404, "Hotel not found");
        Assert.Empty((await ListAsync(_anonymous, list)).Items);
        Assert.False((await (await _admin.GetAsync(url)).ReadDataAsync<HotelDetails>()).IsActive);
        Assert.Single((await ListAsync(_admin, list)).Items);
        Assert.Empty((await ListAsync(_admin, $"{Url}?name={hotel.Name}")).Items);

        await _admin.PutAsJsonAsync(url, Edit(hotel) with { IsActive = true });
        Assert.Equal(HttpStatusCode.OK, (await _anonymous.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task List_filters_and_pages()
    {
        var prefix = Guid.NewGuid().ToString("N");
        foreach (var suffix in new[] { "C", "A", "B" })
        {
            await CreateAsync(NewHotel() with { Name = $"{prefix} {suffix}" });
        }
        await CreateAsync(NewHotel() with { Name = $"{prefix} D", CityId = Giza, CategoryId = ThreeStars });

        var first = await ListAsync(_anonymous, $"{Url}?name={prefix}&pageSize=3");
        var second = await ListAsync(_anonymous, $"{Url}?name={prefix}&pageSize=3&page=2");
        var giza = await ListAsync(_anonymous, $"{Url}?name={prefix}&cityId={Giza}");
        var fiveStars = await ListAsync(_anonymous, $"{Url}?name={prefix}&categoryId={FiveStars}");

        Assert.Equal([$"{prefix} A", $"{prefix} B", $"{prefix} C"], first.Items.Select(h => h.Name));
        Assert.Equal($"{prefix} D", Assert.Single(second.Items).Name);
        Assert.Equal((4, 2), (first.TotalCount, first.TotalPages));
        Assert.Equal("Giza", Assert.Single(giza.Items).City);
        Assert.Equal(3, fiveStars.TotalCount);
    }

    [Fact]
    public async Task Name_filter_treats_wildcards_as_text()
    {
        await CreateAsync(NewHotel());

        Assert.Empty((await ListAsync(_anonymous, $"{Url}?name=%25")).Items);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=2147483647")]
    [InlineData("pageSize=51")]
    [InlineData("page=abc")]
    public async Task Invalid_paging_is_rejected(string query)
    {
        await (await _anonymous.GetAsync($"{Url}?{query}")).AssertErrorAsync(400, "Validation failed");
    }

    [Fact]
    public async Task Lookups_in_use_cannot_be_deleted()
    {
        var city = await CreateLookupAsync("cities");
        var amenity = await CreateLookupAsync("amenities");
        await CreateAsync(NewHotel(amenityIds: [amenity.Id]) with { CityId = city.Id });

        await (await _admin.DeleteAsync($"/api/v1/lookups/cities/{city.Id}"))
            .AssertErrorAsync(409, "The record is still in use");
        await (await _admin.DeleteAsync($"/api/v1/lookups/amenities/{amenity.Id}"))
            .AssertErrorAsync(409, "The record is still in use");
    }

    private static CreateHotelRequest NewHotel(params int[] amenityIds) =>
        new($"Hotel {Guid.NewGuid():N}", "Near the river", "1 Main Street", Cairo, FiveStars, amenityIds);

    private static UpdateHotelRequest Edit(HotelDetails h) => new(
        h.Name, h.Description, h.Address, h.City.Id, h.Category.Id, [.. h.Amenities.Select(a => a.Id)], h.IsActive);

    private async Task<HotelDetails> CreateAsync(CreateHotelRequest request)
    {
        var response = await _admin.PostAsJsonAsync(Url, request);
        response.EnsureSuccessStatusCode();
        return await response.ReadDataAsync<HotelDetails>();
    }

    private async Task<LookupDto> CreateLookupAsync(string lookup)
    {
        var response = await _admin.PostAsJsonAsync(
            $"/api/v1/lookups/{lookup}", new LookupRequest(Guid.NewGuid().ToString("N")));
        return await response.ReadDataAsync<LookupDto>();
    }

    private static async Task<PagedResult<HotelSummary>> ListAsync(HttpClient client, string url) =>
        await (await client.GetAsync(url)).ReadDataAsync<PagedResult<HotelSummary>>();
}
