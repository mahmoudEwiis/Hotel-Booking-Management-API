using System.Net;
using System.Net.Http.Json;
using HotelBooking.Application.Bookings;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Enums;

namespace HotelBooking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class BookingTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Url = "/api/v1/bookings";

    private static readonly DateOnly CheckIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);

    private readonly HttpClient _anonymous = factory.CreateClient();
    private HttpClient _admin = null!;
    private HttpClient _customer = null!;
    private RoomDetails _room = null!;

    public async Task InitializeAsync()
    {
        _admin = await factory.CreateAdminClientAsync();
        _customer = await factory.CreateCustomerClientAsync();
        _room = await _admin.CreateRoomAsync((await _admin.CreateHotelAsync()).Id);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Customer_books_a_room_at_the_server_price()
    {
        var response = await _customer.PostAsJsonAsync(Url, new
        {
            roomId = _room.Id,
            checkIn = CheckIn,
            checkOut = CheckIn.AddDays(3),
            numberOfGuests = 2,
            pricePerNight = 1,
            totalAmount = 1
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = await (await _customer.GetAsync(response.Headers.Location)).ReadDataAsync<BookingDto>();
        Assert.Equal((3, 100m, 300m), (booking.Nights, booking.PricePerNight, booking.TotalAmount));
        Assert.Equal((_room.HotelId, _room.HotelName, _room.RoomNumber),
            (booking.HotelId, booking.HotelName, booking.RoomNumber));
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.NotNull(booking.ExpiresAt);
    }

    [Theory]
    [InlineData(0, 3, HttpStatusCode.Conflict)] // same dates
    [InlineData(1, 1, HttpStatusCode.Conflict)] // inside
    [InlineData(-1, 5, HttpStatusCode.Conflict)] // around
    [InlineData(-2, 3, HttpStatusCode.Conflict)] // covers the first night
    [InlineData(2, 3, HttpStatusCode.Conflict)] // covers the last night
    [InlineData(3, 2, HttpStatusCode.Created)] // starts on the check-out day
    [InlineData(-2, 2, HttpStatusCode.Created)] // ends on the check-in day
    public async Task Overlapping_dates_conflict(int startOffset, int nights, HttpStatusCode expected)
    {
        await _customer.BookOkAsync(_room.Id, CheckIn, nights: 3);

        var response = await _customer.BookAsync(_room.Id, CheckIn.AddDays(startOffset), nights);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Rejected_booking_explains_why()
    {
        await _customer.BookOkAsync(_room.Id, CheckIn);

        await (await _customer.BookAsync(_room.Id, CheckIn)).AssertErrorAsync(409, "Room is not available");
        await (await _customer.BookAsync(_room.Id, CheckIn, nights: 0)).AssertErrorAsync(400, "Validation failed");
        await (await _customer.PostAsJsonAsync(Url, new { roomId = _room.Id })).AssertErrorAsync(400, "Validation failed");
        await (await _customer.BookAsync(_room.Id, CheckIn, guests: 3))
            .AssertErrorAsync(422, "The room takes 1 to 2 guests");
        await (await _customer.BookAsync(_room.Id, CheckIn.AddDays(-60)))
            .AssertErrorAsync(422, "Check-in must not be in the past");
        await (await _customer.BookAsync(999_999, CheckIn)).AssertErrorAsync(404, "Room not found");
        await (await _anonymous.BookAsync(_room.Id, CheckIn)).AssertErrorAsync(401, "Unauthorized");
    }

    [Fact]
    public async Task Deleted_rooms_and_hotels_cannot_be_booked()
    {
        var other = await _admin.CreateRoomAsync(_room.HotelId);
        await _admin.DeleteAsync($"/api/v1/rooms/{other.Id}");
        await (await _customer.BookAsync(other.Id, CheckIn)).AssertErrorAsync(404, "Room not found");

        await _admin.DeleteAsync($"/api/v1/hotels/{_room.HotelId}");
        await (await _customer.BookAsync(_room.Id, CheckIn)).AssertErrorAsync(404, "Room not found");
    }

    [Fact]
    public async Task Cancelled_booking_frees_the_room()
    {
        var booking = await _customer.BookOkAsync(_room.Id, CheckIn);

        var cancelled = await (await _customer.PatchAsync($"{Url}/{booking.Id}/cancel")).ReadDataAsync<BookingDto>();

        Assert.Equal(BookingStatus.Cancelled, cancelled.Status);
        Assert.NotNull(cancelled.CancelledAt);
        await _customer.BookOkAsync(_room.Id, CheckIn);
    }

    [Fact]
    public async Task Expired_pending_booking_frees_the_room_and_cannot_be_confirmed()
    {
        var booking = await _customer.BookOkAsync(_room.Id, CheckIn);

        using (factory.Clock.MoveForward(TimeSpan.FromMinutes(31)))
        {
            await (await _admin.PatchAsync($"{Url}/{booking.Id}/confirm"))
                .AssertErrorAsync(409, "The booking has expired");
            await _customer.BookOkAsync(_room.Id, CheckIn);
        }
    }

    [Fact]
    public async Task Confirmed_booking_does_not_expire()
    {
        var booking = await _customer.BookOkAsync(_room.Id, CheckIn);
        var confirmed = await (await _admin.PatchAsync($"{Url}/{booking.Id}/confirm")).ReadDataAsync<BookingDto>();
        Assert.Equal((BookingStatus.Confirmed, null), (confirmed.Status, confirmed.ExpiresAt));

        using (factory.Clock.MoveForward(TimeSpan.FromMinutes(31)))
        {
            await (await _customer.BookAsync(_room.Id, CheckIn)).AssertErrorAsync(409, "Room is not available");
        }
    }

    [Fact]
    public async Task Status_changes_follow_the_workflow()
    {
        var booking = await _customer.BookOkAsync(_room.Id, CheckIn);
        var url = $"{Url}/{booking.Id}";

        await (await _admin.PatchAsync($"{url}/complete"))
            .AssertErrorAsync(409, "A pending booking can't be completed");
        await _admin.PatchAsync($"{url}/confirm");
        await (await _admin.PatchAsync($"{url}/complete"))
            .AssertErrorAsync(409, "A booking can't be completed before its check-out date");
        await _admin.PatchAsync($"{url}/cancel");
        await (await _admin.PatchAsync($"{url}/confirm"))
            .AssertErrorAsync(409, "A cancelled booking can't be confirmed");
    }

    [Fact]
    public async Task Customers_reach_only_their_own_bookings()
    {
        var booking = await _customer.BookOkAsync(_room.Id, CheckIn);
        var stranger = await factory.CreateCustomerClientAsync();
        var url = $"{Url}/{booking.Id}";

        await (await stranger.GetAsync(url)).AssertErrorAsync(404, "Booking not found");
        await (await stranger.PatchAsync($"{url}/cancel")).AssertErrorAsync(404, "Booking not found");
        Assert.Empty((await ListAsync(stranger, $"{Url}/my-bookings")).Items);
        Assert.Equal(booking.Id, Assert.Single((await ListAsync(_customer, $"{Url}/my-bookings")).Items).Id);
        Assert.Equal(HttpStatusCode.OK, (await _admin.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Admin_actions_are_closed_to_customers()
    {
        var booking = await _customer.BookOkAsync(_room.Id, CheckIn);
        var url = $"{Url}/{booking.Id}";

        await (await _customer.GetAsync(Url)).AssertErrorAsync(403, "Forbidden");
        await (await _customer.PatchAsync($"{url}/confirm")).AssertErrorAsync(403, "Forbidden");
        await (await _customer.PatchAsync($"{url}/complete")).AssertErrorAsync(403, "Forbidden");
        await (await _customer.PutAsJsonAsync(url, new UpdateBookingRequest(CheckIn, CheckIn.AddDays(1), 1)))
            .AssertErrorAsync(403, "Forbidden");
    }

    [Fact]
    public async Task Admin_lists_bookings_with_filters()
    {
        var first = await _customer.BookOkAsync(_room.Id, CheckIn);
        var second = await _customer.BookOkAsync(_room.Id, CheckIn.AddDays(10));
        await _admin.PatchAsync($"{Url}/{first.Id}/confirm");

        Assert.Equal([second.Id, first.Id], await IdsAsync($"hotelId={_room.HotelId}"));
        Assert.Equal([first.Id], await IdsAsync($"roomId={_room.Id}&status=Confirmed"));
        Assert.Equal([second.Id, first.Id], await IdsAsync($"userId={first.UserId}"));
        await (await _admin.GetAsync($"{Url}?status=99")).AssertErrorAsync(400, "Validation failed");

        async Task<IEnumerable<int>> IdsAsync(string query) =>
            (await ListAsync(_admin, $"{Url}?{query}")).Items.Select(b => b.Id);
    }

    [Fact]
    public async Task Admin_changes_dates_without_clashing_with_the_booking_itself()
    {
        var booking = await _customer.BookOkAsync(_room.Id, CheckIn);
        await _customer.BookOkAsync(_room.Id, CheckIn.AddDays(5));
        var url = $"{Url}/{booking.Id}";

        var moved = await (await _admin.PutAsJsonAsync(
            url, new UpdateBookingRequest(CheckIn.AddDays(1), CheckIn.AddDays(5), 1))).ReadDataAsync<BookingDto>();
        Assert.Equal((4, 400m, 1), (moved.Nights, moved.TotalAmount, moved.NumberOfGuests));

        await (await _admin.PutAsJsonAsync(url, new UpdateBookingRequest(CheckIn, CheckIn.AddDays(6), 1)))
            .AssertErrorAsync(409, "Room is not available");
    }

    [Fact]
    public async Task Rooms_and_hotels_with_upcoming_bookings_cannot_be_deactivated()
    {
        var booking = await _customer.BookOkAsync(_room.Id, CheckIn);
        var roomUrl = $"/api/v1/rooms/{_room.Id}";
        var hotelUrl = $"/api/v1/hotels/{_room.HotelId}";
        var hotel = await (await _admin.GetAsync(hotelUrl)).ReadDataAsync<HotelDetails>();
        var roomOff = new UpdateRoomRequest(_room.RoomNumber, _room.RoomType.Id, 2, 100, null, [], false);
        var hotelOff = new UpdateHotelRequest(hotel.Name, null, hotel.Address, 1, 1, [], false);

        const string roomMessage = "The room has current or upcoming bookings";
        const string hotelMessage = "The hotel has current or upcoming bookings";
        await (await _admin.DeleteAsync(roomUrl)).AssertErrorAsync(409, roomMessage);
        await (await _admin.PutAsJsonAsync(roomUrl, roomOff)).AssertErrorAsync(409, roomMessage);
        await (await _admin.DeleteAsync(hotelUrl)).AssertErrorAsync(409, hotelMessage);
        await (await _admin.PutAsJsonAsync(hotelUrl, hotelOff)).AssertErrorAsync(409, hotelMessage);

        await _customer.PatchAsync($"{Url}/{booking.Id}/cancel");
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(roomUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(hotelUrl)).StatusCode);
    }

    [Fact]
    public async Task Availability_lists_only_free_rooms()
    {
        var cheaper = await _admin.CreateRoomAsync(_room.HotelId, price: 50);
        await _customer.BookOkAsync(_room.Id, CheckIn);

        Assert.Equal([cheaper.Id], await AvailableAsync(CheckIn, CheckIn.AddDays(1)));
        Assert.Equal([cheaper.Id, _room.Id], await AvailableAsync(CheckIn.AddDays(3), CheckIn.AddDays(4)));

        const string url = "/api/v1/rooms/availability";
        await (await _anonymous.GetAsync(url)).AssertErrorAsync(400, "Validation failed");
        await (await _anonymous.GetAsync($"{url}?checkIn={CheckIn:O}&checkOut={CheckIn:O}"))
            .AssertErrorAsync(400, "Validation failed");
        await (await _anonymous.GetAsync($"{url}?checkIn=2020-01-01&checkOut=2020-01-02"))
            .AssertErrorAsync(422, "Check-in must not be in the past");

        async Task<IEnumerable<int>> AvailableAsync(DateOnly from, DateOnly to) =>
            (await (await _anonymous.GetAsync(
                $"{url}?hotelId={_room.HotelId}&cityId=1&checkIn={from:O}&checkOut={to:O}"))
                .ReadDataAsync<PagedResult<RoomSummary>>()).Items.Select(r => r.Id);
    }

    [Fact]
    public async Task Hotel_search_needs_one_free_room_that_matches_everything()
    {
        // The only big room is booked, and the free room is too small for 4 guests.
        var big = await _admin.CreateRoomAsync(_room.HotelId, price: 300, capacity: 4);
        await _customer.BookOkAsync(big.Id, CheckIn);
        var dates = $"&checkIn={CheckIn:O}&checkOut={CheckIn.AddDays(2):O}";

        var anyRoom = Assert.Single(await SearchAsync(""));
        Assert.Equal((100m, 2), (anyRoom.PriceFrom, anyRoom.MatchingRooms));
        var freeRoom = Assert.Single(await SearchAsync(dates));
        Assert.Equal((100m, 1), (freeRoom.PriceFrom, freeRoom.MatchingRooms));
        Assert.Single(await SearchAsync("&guests=4"));
        Assert.Empty(await SearchAsync($"&guests=4{dates}"));
        Assert.Empty(await SearchAsync($"&minPrice=200{dates}"));
        await (await _anonymous.GetAsync($"/api/v1/hotels/search?checkIn={CheckIn:O}"))
            .AssertErrorAsync(400, "Validation failed");

        async Task<IReadOnlyList<HotelSearchResult>> SearchAsync(string query) =>
            (await (await _anonymous.GetAsync($"/api/v1/hotels/search?name={_room.HotelName}{query}"))
                .ReadDataAsync<PagedResult<HotelSearchResult>>()).Items;
    }

    [Fact]
    public async Task Hotel_search_sorts_by_price()
    {
        var city = await (await _admin.PostAsJsonAsync("/api/v1/lookups/cities", new { name = Guid.NewGuid().ToString("N") }))
            .ReadDataAsync<Application.Lookups.LookupDto>();
        foreach (var price in new[] { 300, 100, 200 })
        {
            await _admin.CreateRoomAsync((await _admin.CreateHotelAsync(city.Id)).Id, price);
        }

        var result = await (await _anonymous.GetAsync($"/api/v1/hotels/search?cityId={city.Id}&sortBy=Price"))
            .ReadDataAsync<PagedResult<HotelSearchResult>>();

        Assert.Equal([100m, 200m, 300m], result.Items.Select(h => h.PriceFrom));
    }

    private static async Task<PagedResult<BookingDto>> ListAsync(HttpClient client, string url) =>
        await (await client.GetAsync(url)).ReadDataAsync<PagedResult<BookingDto>>();
}
