using System.Net.Http.Json;
using HotelBooking.Application.Bookings;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Rooms;

namespace HotelBooking.IntegrationTests;

internal static class TestData
{
    public static async Task<HotelDetails> CreateHotelAsync(this HttpClient admin, int cityId = 1)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/hotels",
            new CreateHotelRequest($"Hotel {Guid.NewGuid():N}", null, "1 Main Street", cityId, 1, []));
        response.EnsureSuccessStatusCode();
        return await response.ReadDataAsync<HotelDetails>();
    }

    public static async Task<RoomDetails> CreateRoomAsync(
        this HttpClient admin, int hotelId, decimal price = 100, int capacity = 2)
    {
        var response = await admin.PostAsJsonAsync($"/api/v1/hotels/{hotelId}/rooms",
            new CreateRoomRequest(Guid.NewGuid().ToString("N")[..10], 2, capacity, price, null, []));
        response.EnsureSuccessStatusCode();
        return await response.ReadDataAsync<RoomDetails>();
    }

    public static Task<HttpResponseMessage> BookAsync(
        this HttpClient client, int roomId, DateOnly checkIn, int nights = 3, int guests = 2) =>
        client.PostAsJsonAsync("/api/v1/bookings",
            new CreateBookingRequest(roomId, checkIn, checkIn.AddDays(nights), guests));

    public static async Task<BookingDto> BookOkAsync(
        this HttpClient client, int roomId, DateOnly checkIn, int nights = 3, int guests = 2)
    {
        var response = await client.BookAsync(roomId, checkIn, nights, guests);
        response.EnsureSuccessStatusCode();
        return await response.ReadDataAsync<BookingDto>();
    }

    public static Task<HttpResponseMessage> PatchAsync(this HttpClient client, string url) =>
        client.PatchAsync(url, null);
}
