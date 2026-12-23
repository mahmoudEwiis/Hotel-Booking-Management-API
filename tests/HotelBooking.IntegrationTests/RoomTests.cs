using System.Net;
using System.Net.Http.Json;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Lookups;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class RoomTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Url = "/api/v1/rooms";
    private const int Single = 1, Double = 2, WiFi = 1, Pool = 2, Gym = 4;

    private readonly HttpClient _anonymous = factory.CreateClient();
    private HttpClient _admin = null!;
    private HotelDetails _hotel = null!;

    public async Task InitializeAsync()
    {
        _admin = await factory.CreateAdminClientAsync();
        _hotel = await CreateHotelAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Admin_adds_a_room_that_everyone_can_read()
    {
        var response = await PostAsync(_hotel.Id, NewRoom("101") with { AmenityIds = [WiFi, Pool, Pool] });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var room = await (await _anonymous.GetAsync(response.Headers.Location)).ReadDataAsync<RoomDetails>();
        Assert.Equal((_hotel.Id, _hotel.Name, "101"), (room.HotelId, room.HotelName, room.RoomNumber));
        Assert.Equal((Double, "Double"), (room.RoomType.Id, room.RoomType.Name));
        Assert.Equal((2, 99.50m), (room.Capacity, room.PricePerNight));
        Assert.Equal([WiFi, Pool], room.Amenities.Select(a => a.Id).Order());
    }

    [Fact]
    public async Task Only_admins_can_change_rooms()
    {
        var customer = await factory.CreateCustomerClientAsync();
        var room = await CreateAsync(NewRoom("101"));
        var hotelRooms = $"/api/v1/hotels/{_hotel.Id}/rooms";

        await (await _anonymous.PostAsJsonAsync(hotelRooms, NewRoom("1"))).AssertErrorAsync(401, "Unauthorized");
        await (await customer.PostAsJsonAsync(hotelRooms, NewRoom("1"))).AssertErrorAsync(403, "Forbidden");
        await (await customer.PutAsJsonAsync($"{Url}/{room.Id}", Edit(room))).AssertErrorAsync(403, "Forbidden");
        await (await customer.DeleteAsync($"{Url}/{room.Id}")).AssertErrorAsync(403, "Forbidden");
    }

    [Fact]
    public async Task Room_number_is_unique_within_a_hotel_only()
    {
        await CreateAsync(NewRoom("101"));
        var other = await CreateHotelAsync();

        await (await PostAsync(_hotel.Id, NewRoom(" 101 ")))
            .AssertErrorAsync(409, "A record with the same unique values already exists");
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(other.Id, NewRoom("101"))).StatusCode);
    }

    [Fact]
    public async Task Unknown_hotel_is_not_found()
    {
        await (await PostAsync(999_999, NewRoom("101"))).AssertErrorAsync(404, "Hotel not found");
        await (await _anonymous.GetAsync("/api/v1/hotels/999999/rooms")).AssertErrorAsync(404, "Hotel not found");
    }

    [Fact]
    public async Task Unknown_references_are_reported_per_field()
    {
        var body = await (await PostAsync(
                _hotel.Id, NewRoom("101") with { RoomTypeId = 9999, AmenityIds = [9999] }))
            .AssertErrorAsync(400, "Validation failed");

        Assert.Equal(["AmenityIds", "RoomTypeId"],
            body.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).Order());
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(51, 100)]
    [InlineData(2, 0)]
    [InlineData(2, -5)]
    [InlineData(2, 10.999)]
    [InlineData(2, 1000001)]
    public async Task Invalid_capacity_or_price_is_rejected(int capacity, double price)
    {
        await (await PostAsync(
                _hotel.Id, NewRoom("101") with { Capacity = capacity, PricePerNight = (decimal)price }))
            .AssertErrorAsync(400, "Validation failed");
    }

    [Fact]
    public async Task Database_rejects_a_free_room_even_without_the_api()
    {
        var typeId = Single;
        await Assert.ThrowsAsync<DbUpdateException>(() => factory.WithDbAsync(db =>
        {
            db.Rooms.Add(new Room { RoomNumber = "X", HotelId = _hotel.Id, RoomTypeId = typeId, Capacity = 1 });
            return db.SaveChangesAsync();
        }));
    }

    [Fact]
    public async Task Update_replaces_details_and_amenities()
    {
        var room = await CreateAsync(NewRoom("101") with { AmenityIds = [WiFi, Pool] });

        var updated = await (await _admin.PutAsJsonAsync($"{Url}/{room.Id}", Edit(room) with
        {
            RoomNumber = "102",
            RoomTypeId = Single,
            Capacity = 1,
            PricePerNight = 50,
            AmenityIds = [Pool, Gym]
        })).ReadDataAsync<RoomDetails>();

        Assert.Equal(("102", "Single", 1, 50m),
            (updated.RoomNumber, updated.RoomType.Name, updated.Capacity, updated.PricePerNight));
        Assert.Equal([Pool, Gym], updated.Amenities.Select(a => a.Id).Order());
        Assert.Equal(_hotel.Id, updated.HotelId);
    }

    [Fact]
    public async Task Deleted_room_is_hidden_keeps_its_number_and_can_be_restored()
    {
        var room = await CreateAsync(NewRoom("101"));
        var url = $"{Url}/{room.Id}";
        var list = $"/api/v1/hotels/{_hotel.Id}/rooms?includeInactive=true";

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(url)).StatusCode);

        await (await _anonymous.GetAsync(url)).AssertErrorAsync(404, "Room not found");
        Assert.Empty((await ListRoomsAsync(_anonymous, list)).Items);
        Assert.Single((await ListRoomsAsync(_admin, list)).Items);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(_hotel.Id, NewRoom("101"))).StatusCode);

        await _admin.PutAsJsonAsync(url, Edit(room) with { IsActive = true });
        Assert.Equal(HttpStatusCode.OK, (await _anonymous.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Rooms_of_a_deleted_hotel_are_hidden()
    {
        var room = await CreateAsync(NewRoom("101"));
        await _admin.DeleteAsync($"/api/v1/hotels/{_hotel.Id}");

        await (await _anonymous.GetAsync($"{Url}/{room.Id}")).AssertErrorAsync(404, "Room not found");
        await (await _anonymous.GetAsync($"/api/v1/hotels/{_hotel.Id}/rooms"))
            .AssertErrorAsync(404, "Hotel not found");
        Assert.Empty((await ListRoomsAsync(_anonymous, $"{Url}?hotelId={_hotel.Id}")).Items);
        Assert.Equal(HttpStatusCode.OK, (await _admin.GetAsync($"{Url}/{room.Id}")).StatusCode);
    }

    [Theory]
    [InlineData("", "cheap,middle,large")]
    [InlineData("&guests=3", "large")]
    [InlineData("&roomTypeId=1", "cheap")]
    [InlineData("&minPrice=100", "middle,large")]
    [InlineData("&maxPrice=100", "cheap,middle")]
    [InlineData("&minPrice=60&maxPrice=150", "middle")]
    [InlineData("&pageSize=1&page=2", "middle")]
    public async Task List_filters_pages_and_sorts_by_price(string query, string expected)
    {
        await CreateAsync(NewRoom("large") with { Capacity = 4, PricePerNight = 200 });
        await CreateAsync(NewRoom("cheap") with { RoomTypeId = Single, Capacity = 1, PricePerNight = 50 });
        await CreateAsync(NewRoom("middle") with { PricePerNight = 100 });

        var all = await ListRoomsAsync(_anonymous, $"{Url}?hotelId={_hotel.Id}{query}");
        var nested = await ListRoomsAsync(_anonymous, $"/api/v1/hotels/{_hotel.Id}/rooms?{query.TrimStart('&')}");

        Assert.Equal(expected.Split(','), all.Items.Select(r => r.RoomNumber));
        Assert.Equal(expected.Split(','), nested.Items.Select(r => r.RoomNumber));
    }

    [Theory]
    [InlineData("/api/v1/rooms?minPrice=100&maxPrice=50")]
    [InlineData("/api/v1/rooms?guests=0")]
    [InlineData("/api/v1/rooms?pageSize=51")]
    [InlineData("/api/v1/hotels?minPrice=100&maxPrice=50")]
    [InlineData("/api/v1/hotels?minPrice=-1")]
    public async Task Invalid_filters_are_rejected(string url)
    {
        await (await _anonymous.GetAsync(url)).AssertErrorAsync(400, "Validation failed");
    }

    [Fact]
    public async Task Hotel_price_filter_needs_one_active_room_in_range()
    {
        await CreateAsync(NewRoom("cheap") with { PricePerNight = 50 });
        await CreateAsync(NewRoom("expensive") with { PricePerNight = 500 });
        var deleted = await CreateAsync(NewRoom("deleted") with { PricePerNight = 1000 });
        await _admin.DeleteAsync($"{Url}/{deleted.Id}");

        Assert.True(await HotelMatchesAsync("minPrice=40&maxPrice=60"));
        Assert.True(await HotelMatchesAsync("minPrice=500"));
        Assert.True(await HotelMatchesAsync("maxPrice=50"));
        Assert.False(await HotelMatchesAsync("minPrice=100&maxPrice=200"));
        Assert.False(await HotelMatchesAsync("minPrice=900"));

        async Task<bool> HotelMatchesAsync(string query) =>
            (await (await _anonymous.GetAsync($"/api/v1/hotels?name={_hotel.Name}&{query}"))
                .ReadDataAsync<PagedResult<HotelSummary>>()).TotalCount == 1;
    }

    [Fact]
    public async Task Room_type_in_use_cannot_be_deleted()
    {
        var type = await (await _admin.PostAsJsonAsync(
            "/api/v1/lookups/room-types", new LookupRequest(Guid.NewGuid().ToString("N")))).ReadDataAsync<LookupDto>();
        await CreateAsync(NewRoom("101") with { RoomTypeId = type.Id });

        await (await _admin.DeleteAsync($"/api/v1/lookups/room-types/{type.Id}"))
            .AssertErrorAsync(409, "The record is still in use");
    }

    private static CreateRoomRequest NewRoom(string number) => new(number, Double, 2, 99.50m, null, []);

    private static UpdateRoomRequest Edit(RoomDetails r) => new(
        r.RoomNumber, r.RoomType.Id, r.Capacity, r.PricePerNight, r.Description,
        [.. r.Amenities.Select(a => a.Id)], r.IsActive);

    private Task<HttpResponseMessage> PostAsync(int hotelId, CreateRoomRequest request) =>
        _admin.PostAsJsonAsync($"/api/v1/hotels/{hotelId}/rooms", request);

    private async Task<RoomDetails> CreateAsync(CreateRoomRequest request)
    {
        var response = await PostAsync(_hotel.Id, request);
        response.EnsureSuccessStatusCode();
        return await response.ReadDataAsync<RoomDetails>();
    }

    private async Task<HotelDetails> CreateHotelAsync()
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/hotels",
            new CreateHotelRequest($"Hotel {Guid.NewGuid():N}", null, "1 Main Street", 1, 1, []));
        response.EnsureSuccessStatusCode();
        return await response.ReadDataAsync<HotelDetails>();
    }

    private static async Task<PagedResult<RoomSummary>> ListRoomsAsync(HttpClient client, string url) =>
        await (await client.GetAsync(url)).ReadDataAsync<PagedResult<RoomSummary>>();
}
