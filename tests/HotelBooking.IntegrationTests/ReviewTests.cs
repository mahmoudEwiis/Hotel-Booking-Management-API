using System.Net;
using System.Net.Http.Json;
using HotelBooking.Application.Bookings;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Lookups;
using HotelBooking.Application.Reviews;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ReviewTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Url = "/api/v1/reviews";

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
    public async Task Reviews_show_on_the_hotel_with_their_average()
    {
        var hotelUrl = $"/api/v1/hotels/{_room.HotelId}";
        var before = await (await _anonymous.GetAsync(hotelUrl)).ReadDataAsync<HotelDetails>();
        Assert.Equal((null, 0), (before.AverageRating, before.ReviewCount));

        await ReviewOkAsync(await StayAsync(), 5, "  Great stay  ");
        await ReviewOkAsync(await StayAsync(), 4, null);
        var last = await ReviewAsync(await StayAsync(), 4, " ");

        Assert.Equal(HttpStatusCode.Created, last.StatusCode);
        var reviews = (await (await _anonymous.GetAsync(last.Headers.Location))
            .ReadDataAsync<PagedResult<HotelReview>>()).Items;
        Assert.Equal([4, 4, 5], reviews.Select(r => r.Rating));
        Assert.Equal([null, null, "Great stay"], reviews.Select(r => r.Comment));
        // The customer is called "Test Customer"; only the first name is public.
        Assert.All(reviews, r => Assert.Equal("Test", r.Author));

        var after = await (await _anonymous.GetAsync(hotelUrl)).ReadDataAsync<HotelDetails>();
        Assert.Equal((4.3m, 3), (after.AverageRating, after.ReviewCount));
        var listed = Assert.Single((await (await _anonymous.GetAsync($"/api/v1/hotels?name={_room.HotelName}"))
            .ReadDataAsync<PagedResult<HotelSummary>>()).Items);
        Assert.Equal((4.3m, 3), (listed.AverageRating, listed.ReviewCount));
    }

    [Fact]
    public async Task Only_the_guest_of_a_completed_stay_can_review_it_once()
    {
        var upcoming = await _customer.BookOkAsync(_room.Id, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(60));
        await (await ReviewAsync(upcoming, 5)).AssertErrorAsync(409, "Only a completed stay can be reviewed");

        var stay = await StayAsync();
        var stranger = await factory.CreateCustomerClientAsync();
        var request = new CreateReviewRequest(stay.Id, 5, null);
        await (await stranger.PostAsJsonAsync(Url, request)).AssertErrorAsync(404, "Booking not found");
        await (await _admin.PostAsJsonAsync(Url, request)).AssertErrorAsync(404, "Booking not found");
        await (await _anonymous.PostAsJsonAsync(Url, request)).AssertErrorAsync(401, "Unauthorized");
        await (await ReviewAsync(stay, 0)).AssertErrorAsync(400, "Validation failed");
        await (await ReviewAsync(stay, 6)).AssertErrorAsync(400, "Validation failed");
        await (await ReviewAsync(stay, 5, new string('x', 2001))).AssertErrorAsync(400, "Validation failed");

        await ReviewOkAsync(stay, 5);
        await (await ReviewAsync(stay, 1)).AssertErrorAsync(409, "This booking already has a review");
    }

    [Fact]
    public async Task Parallel_reviews_of_one_booking_create_one()
    {
        var stay = await StayAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => ReviewAsync(stay, 5)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Author_edits_and_author_or_admin_deletes()
    {
        var review = await ReviewOkAsync(await StayAsync(), 2, "Bad");
        var url = $"{Url}/{review.Id}";
        var stranger = await factory.CreateCustomerClientAsync();
        var edit = new UpdateReviewRequest(4, "Better");

        await (await stranger.PutAsJsonAsync(url, edit)).AssertErrorAsync(403, "Only the author can edit a review");
        await (await _admin.PutAsJsonAsync(url, edit)).AssertErrorAsync(403, "Only the author can edit a review");
        await (await stranger.DeleteAsync(url))
            .AssertErrorAsync(403, "Only the author or an admin can delete a review");

        var edited = await (await _customer.PutAsJsonAsync(url, edit)).ReadDataAsync<ReviewDetails>();
        Assert.Equal((4, "Better"), (edited.Rating, edited.Comment));
        Assert.NotNull(edited.UpdatedAt);

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(url)).StatusCode);
        await (await _customer.DeleteAsync(url)).AssertErrorAsync(404, "Review not found");
    }

    [Fact]
    public async Task Admin_lists_all_reviews_with_filters()
    {
        var review = await ReviewOkAsync(await StayAsync(), 3);

        await (await _customer.GetAsync(Url)).AssertErrorAsync(403, "Forbidden");
        Assert.Equal(review, Assert.Single(await ListAsync($"hotelId={_room.HotelId}&rating=3")));
        Assert.Equal(review, Assert.Single(await ListAsync($"userId={review.UserId}")));
        Assert.Empty(await ListAsync($"hotelId={_room.HotelId}&rating=4"));

        async Task<IReadOnlyList<ReviewDetails>> ListAsync(string query) =>
            (await (await _admin.GetAsync($"{Url}?{query}")).ReadDataAsync<PagedResult<ReviewDetails>>()).Items;
    }

    [Fact]
    public async Task Reviews_of_hidden_or_unknown_hotels_are_not_public()
    {
        var hotel = await _admin.CreateHotelAsync();
        await _admin.DeleteAsync($"/api/v1/hotels/{hotel.Id}");

        await (await _anonymous.GetAsync($"/api/v1/hotels/{hotel.Id}/reviews")).AssertErrorAsync(404, "Hotel not found");
        await (await _anonymous.GetAsync("/api/v1/hotels/999999/reviews")).AssertErrorAsync(404, "Hotel not found");
        Assert.Equal(HttpStatusCode.OK, (await _admin.GetAsync($"/api/v1/hotels/{hotel.Id}/reviews")).StatusCode);
    }

    [Fact]
    public async Task Hotels_filter_and_sort_by_rating()
    {
        var city = await (await _admin.PostAsJsonAsync(
            "/api/v1/lookups/cities", new { name = Guid.NewGuid().ToString("N") })).ReadDataAsync<LookupDto>();
        var hotelIds = new Dictionary<int, int>(); // rating -> hotel
        foreach (var rating in new[] { 3, 0, 5 })
        {
            var hotel = await _admin.CreateHotelAsync(city.Id);
            hotelIds[rating] = hotel.Id;
            var room = await _admin.CreateRoomAsync(hotel.Id);
            if (rating > 0)
            {
                await ReviewOkAsync(await factory.CompleteStayAsync(_admin, _customer, room.Id), rating);
            }
        }

        var sorted = await SearchAsync("/search", "&sortBy=Rating");
        Assert.Equal([hotelIds[5], hotelIds[3], hotelIds[0]], sorted.Select(h => h.Id));
        Assert.Equal([5m, 3m, null], sorted.Select(h => h.AverageRating));
        Assert.Equal([hotelIds[5]], (await SearchAsync("/search", "&minRating=3.5")).Select(h => h.Id));
        Assert.Equal(2, (await SearchAsync("", "&minRating=3")).Count);
        await (await _anonymous.GetAsync("/api/v1/hotels/search?minRating=6")).AssertErrorAsync(400, "Validation failed");

        async Task<IReadOnlyList<HotelSearchResult>> SearchAsync(string path, string query) =>
            (await (await _anonymous.GetAsync($"/api/v1/hotels{path}?cityId={city.Id}{query}"))
                .ReadDataAsync<PagedResult<HotelSearchResult>>()).Items;
    }

    [Fact]
    public async Task Demo_data_is_a_completed_stay_and_is_created_once()
    {
        const string email = "demo@example.com";
        await using var demo = factory.WithWebHostBuilder(builder => builder
            .UseSetting("SeedDemo:Email", email)
            .UseSetting("SeedDemo:Password", ApiFactory.Password));
        demo.CreateClient();
        await demo.Services.SeedDemoDataAsync();

        var customer = factory.CreateClient((await factory.LoginAsync(email)).AccessToken);
        var booking = Assert.Single((await (await customer.GetAsync("/api/v1/bookings/my-bookings"))
            .ReadDataAsync<PagedResult<BookingDto>>()).Items);
        Assert.Equal((BookingStatus.Completed, PaymentStatus.Paid), (booking.Status, booking.LatestPayment!.Status));
        Assert.Equal(1, await factory.WithDbAsync(db => db.Hotels.CountAsync(h => h.Name == booking.HotelName)));
        Assert.Equal(HttpStatusCode.Created,
            (await customer.PostAsJsonAsync(Url, new CreateReviewRequest(booking.Id, 5, null))).StatusCode);
    }

    private Task<BookingDto> StayAsync() => factory.CompleteStayAsync(_admin, _customer, _room.Id, _nextStay += 5);

    private int _nextStay = 5;

    private Task<HttpResponseMessage> ReviewAsync(BookingDto booking, int rating, string? comment = null) =>
        _customer.PostAsJsonAsync(Url, new CreateReviewRequest(booking.Id, rating, comment));

    private async Task<ReviewDetails> ReviewOkAsync(BookingDto booking, int rating, string? comment = null)
    {
        var response = await ReviewAsync(booking, rating, comment);
        response.EnsureSuccessStatusCode();
        return await response.ReadDataAsync<ReviewDetails>();
    }
}
