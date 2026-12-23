using System.Net.Http.Json;
using HotelBooking.Application.Bookings;
using HotelBooking.Application.Hotels;
using HotelBooking.Application.Payments;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Enums;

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

    public static Task<HttpResponseMessage> PayAsync(
        this HttpClient customer, int bookingId, PaymentMethod method = PaymentMethod.Card) =>
        customer.PostAsJsonAsync("/api/v1/payments", new CreatePaymentRequest(bookingId, method));

    public static Task<HttpResponseMessage> SettleAsync(
        this HttpClient admin, int paymentId, PaymentStatus status) =>
        admin.PatchAsJsonAsync($"/api/v1/payments/{paymentId}/status", new UpdatePaymentStatusRequest(status));

    /// <summary>Pays for the booking and confirms it.</summary>
    public static async Task<BookingDto> ConfirmPaidAsync(this HttpClient admin, HttpClient customer, int bookingId)
    {
        var payment = await (await customer.PayAsync(bookingId)).ReadDataAsync<PaymentDto>();
        (await admin.SettleAsync(payment.Id, PaymentStatus.Paid)).EnsureSuccessStatusCode();
        var response = await admin.PatchAsync($"/api/v1/bookings/{bookingId}/confirm");
        response.EnsureSuccessStatusCode();
        return await response.ReadDataAsync<BookingDto>();
    }

    /// <summary>Creates a stay that has ended, by moving the clock past it for a moment.</summary>
    public static async Task<BookingDto> CompleteStayAsync(
        this ApiFactory factory, HttpClient admin, HttpClient customer, int roomId, int startsInDays = 30)
    {
        var checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(startsInDays);
        var booking = await customer.BookOkAsync(roomId, checkIn);
        await admin.ConfirmPaidAsync(customer, booking.Id);
        using (factory.Clock.MoveForward(TimeSpan.FromDays(startsInDays + 5)))
        {
            var response = await admin.PatchAsync($"/api/v1/bookings/{booking.Id}/complete");
            response.EnsureSuccessStatusCode();
            return await response.ReadDataAsync<BookingDto>();
        }
    }

    public static Task<HttpResponseMessage> PatchAsync(this HttpClient client, string url) =>
        client.PatchAsync(url, null);
}
