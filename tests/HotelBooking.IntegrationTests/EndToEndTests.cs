using System.Net;
using System.Net.Http.Json;
using HotelBooking.Application.Auth;
using HotelBooking.Application.Bookings;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Lookups;
using HotelBooking.Application.Payments;
using HotelBooking.Application.Reviews;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Enums;

namespace HotelBooking.IntegrationTests;

/// <summary>The project's acceptance scenario, from an empty city to a reviewed stay.</summary>
[Collection(ApiCollection.Name)]
public class EndToEndTests(ApiFactory factory)
{
    [Fact]
    public async Task Full_booking_scenario()
    {
        var unique = Guid.NewGuid().ToString("N");
        var visitor = factory.CreateClient();
        var checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        var checkOut = checkIn.AddDays(3);

        // 1. The admin signs in and gets a JWT.
        var admin = factory.CreateClient((await factory.LoginAsync(ApiFactory.AdminEmail)).AccessToken);

        // 2. The admin adds a city, a category and a hotel.
        var city = await PostAsync<LookupDto>(admin, "lookups/cities", new LookupRequest($"City {unique}"));
        var category = await PostAsync<LookupDto>(
            admin, "lookups/hotel-categories", new LookupRequest($"Category {unique}"));
        var hotel = await PostAsync<HotelDetails>(admin, "hotels",
            new CreateHotelRequest($"Hotel {unique}", null, "1 Main Street", city.Id, category.Id, [1, 2]));

        // 3. The admin adds a room type and a room.
        var roomType = await PostAsync<LookupDto>(admin, "lookups/room-types", new LookupRequest($"Type {unique}"));
        var room = await PostAsync<RoomDetails>(admin, $"hotels/{hotel.Id}/rooms",
            new CreateRoomRequest("101", roomType.Id, 2, 100, null, [1]));

        // 4. A customer registers and signs in.
        var email = $"{unique}@example.com";
        await PostAsync<UserProfile>(visitor, "auth/register",
            new RegisterRequest("Nour Adel", email, ApiFactory.Password, null));
        var customer = factory.CreateClient((await factory.LoginAsync(email)).AccessToken);

        // 5. The customer finds the hotel and a free room.
        var stay = $"checkIn={checkIn:O}&checkOut={checkOut:O}&guests=2";
        var found = await GetAsync<PagedResult<HotelSearchResult>>(customer, $"hotels/search?cityId={city.Id}&{stay}");
        Assert.Equal((hotel.Id, 100m), (Assert.Single(found.Items).Id, found.Items[0].PriceFrom));
        var free = await GetAsync<PagedResult<RoomSummary>>(customer, $"rooms/availability?hotelId={hotel.Id}&{stay}");
        Assert.Equal(room.Id, Assert.Single(free.Items).Id);

        // 6. The customer books it: 3 nights at 100.
        var booking = await PostAsync<BookingDto>(customer, "bookings",
            new CreateBookingRequest(room.Id, checkIn, checkOut, 2));
        Assert.Equal((BookingStatus.Pending, 300m), (booking.Status, booking.TotalAmount));

        // 7. The customer pays, and the admin accepts the payment.
        var payment = await PostAsync<PaymentDto>(customer, "payments",
            new CreatePaymentRequest(booking.Id, PaymentMethod.Card));
        Assert.Equal(300m, payment.Amount);
        await PatchAsync<PaymentDto>(admin, $"payments/{payment.Id}/status",
            new UpdatePaymentStatusRequest(PaymentStatus.Paid));

        // 8. The admin confirms the booking.
        Assert.Equal(BookingStatus.Confirmed,
            (await PatchAsync<BookingDto>(admin, $"bookings/{booking.Id}/confirm")).Status);

        // 9. The customer sees the booking and reviews the hotel after the stay.
        var mine = await GetAsync<PagedResult<BookingDto>>(customer, "bookings/my-bookings");
        Assert.Equal((booking.Id, BookingStatus.Confirmed), (Assert.Single(mine.Items).Id, mine.Items[0].Status));
        var review = new CreateReviewRequest(booking.Id, 5, "Great stay");
        Assert.Equal(HttpStatusCode.Conflict, (await customer.PostAsJsonAsync("/api/v1/reviews", review)).StatusCode);

        // 10. Nobody else can book the same room for the same nights.
        var other = await factory.CreateCustomerClientAsync();
        await (await other.BookAsync(room.Id, checkIn)).AssertErrorAsync(409, "Room is not available");
        Assert.Empty((await GetAsync<PagedResult<RoomSummary>>(
            other, $"rooms/availability?hotelId={hotel.Id}&{stay}")).Items);

        // Back to step 9, once the stay is over.
        using (factory.Clock.MoveForward(TimeSpan.FromDays(35)))
        {
            Assert.Equal(BookingStatus.Completed,
                (await PatchAsync<BookingDto>(admin, $"bookings/{booking.Id}/complete")).Status);
            await PostAsync<ReviewDetails>(customer, "reviews", review);
        }
        Assert.Equal(5m, (await GetAsync<HotelDetails>(visitor, $"hotels/{hotel.Id}")).AverageRating);
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string path) =>
        await ReadAsync<T>(await client.GetAsync($"/api/v1/{path}"));

    private static async Task<T> PostAsync<T>(HttpClient client, string path, object body) =>
        await ReadAsync<T>(await client.PostAsJsonAsync($"/api/v1/{path}", body));

    private static async Task<T> PatchAsync<T>(HttpClient client, string path, object? body = null) =>
        await ReadAsync<T>(await client.PatchAsync($"/api/v1/{path}", body is null ? null : JsonContent.Create(body)));

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.ReadDataAsync<T>();
    }
}
