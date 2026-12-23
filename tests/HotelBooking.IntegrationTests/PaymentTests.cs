using System.Net;
using System.Net.Http.Json;
using HotelBooking.Application.Bookings;
using HotelBooking.Application.Common.Models;
using HotelBooking.Application.Payments;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class PaymentTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Url = "/api/v1/payments";
    private const string NeedsPayment = "The booking must be paid, or have a cash payment, to be confirmed";

    private static readonly DateOnly CheckIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);

    private HttpClient _admin = null!;
    private HttpClient _customer = null!;
    private RoomDetails _room = null!;
    private BookingDto _booking = null!;

    private string BookingUrl => $"/api/v1/bookings/{_booking.Id}";

    public async Task InitializeAsync()
    {
        _admin = await factory.CreateAdminClientAsync();
        _customer = await factory.CreateCustomerClientAsync();
        _room = await _admin.CreateRoomAsync((await _admin.CreateHotelAsync()).Id);
        _booking = await _customer.BookOkAsync(_room.Id, CheckIn);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Payment_takes_its_amount_from_the_booking()
    {
        var response = await _customer.PostAsJsonAsync(
            Url, new { bookingId = _booking.Id, method = "Card", amount = 1, status = "Paid" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payment = await (await _customer.GetAsync(response.Headers.Location)).ReadDataAsync<PaymentDto>();
        Assert.Equal((300m, PaymentMethod.Card, PaymentStatus.Pending), (payment.Amount, payment.Method, payment.Status));
        Assert.Equal(payment, (await GetBookingAsync()).LatestPayment);
    }

    [Fact]
    public async Task Booking_waits_for_a_pending_payment()
    {
        await PayOkAsync();

        using (factory.Clock.MoveForward(TimeSpan.FromHours(5)))
        {
            await (await _customer.BookAsync(_room.Id, CheckIn)).AssertErrorAsync(409, "Room is not available");
        }
    }

    [Fact]
    public async Task Failed_payment_gives_a_new_hold_to_try_again()
    {
        var failed = await PayOkAsync();
        using (factory.Clock.MoveForward(TimeSpan.FromHours(5)))
        {
            await _admin.SettleAsync(failed.Id, PaymentStatus.Failed);
            var retry = await PayOkAsync();
            Assert.Equal(retry.Id, (await GetBookingAsync()).LatestPayment!.Id);
            await _admin.SettleAsync(retry.Id, PaymentStatus.Failed);
        }
        using (factory.Clock.MoveForward(TimeSpan.FromHours(6)))
        {
            await (await _customer.PayAsync(_booking.Id)).AssertErrorAsync(409, "The booking has expired");
            await _customer.BookOkAsync(_room.Id, CheckIn);
        }
    }

    [Fact]
    public async Task Card_must_be_paid_before_confirming()
    {
        await (await _admin.PatchAsync($"{BookingUrl}/confirm")).AssertErrorAsync(409, NeedsPayment);
        var payment = await PayOkAsync();
        await (await _admin.PatchAsync($"{BookingUrl}/confirm")).AssertErrorAsync(409, NeedsPayment);

        await _admin.SettleAsync(payment.Id, PaymentStatus.Paid);

        Assert.Equal(HttpStatusCode.OK, (await _admin.PatchAsync($"{BookingUrl}/confirm")).StatusCode);
    }

    [Fact]
    public async Task Cash_can_be_paid_after_confirming_but_before_completing()
    {
        var payment = await PayOkAsync(PaymentMethod.Cash);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PatchAsync($"{BookingUrl}/confirm")).StatusCode);

        using (factory.Clock.MoveForward(TimeSpan.FromDays(35)))
        {
            await (await _admin.PatchAsync($"{BookingUrl}/complete"))
                .AssertErrorAsync(409, "The booking must be paid to be completed");
            await _admin.SettleAsync(payment.Id, PaymentStatus.Paid);
            Assert.Equal(HttpStatusCode.OK, (await _admin.PatchAsync($"{BookingUrl}/complete")).StatusCode);
        }
    }

    [Theory]
    [InlineData(true, PaymentStatus.Refunded)]
    [InlineData(false, PaymentStatus.Failed)]
    public async Task Cancelling_closes_the_payment(bool paid, PaymentStatus expected)
    {
        var payment = await PayOkAsync();
        if (paid)
        {
            await _admin.SettleAsync(payment.Id, PaymentStatus.Paid);
        }

        var cancelled = await (await _customer.PatchAsync($"{BookingUrl}/cancel")).ReadDataAsync<BookingDto>();

        Assert.Equal(expected, cancelled.LatestPayment!.Status);
        await (await _customer.PayAsync(_booking.Id)).AssertErrorAsync(409, "A cancelled booking can't be paid");
        await (await _admin.SettleAsync(payment.Id, PaymentStatus.Paid)).AssertErrorAsync(
            409, $"A {expected.ToString().ToLowerInvariant()} payment can't be changed");
    }

    [Fact]
    public async Task Paid_booking_keeps_its_dates()
    {
        await PayOkAsync();

        await (await _admin.PutAsJsonAsync(BookingUrl, new UpdateBookingRequest(CheckIn, CheckIn.AddDays(5), 1)))
            .AssertErrorAsync(409, "A booking with an active payment can't be changed");
    }

    [Fact]
    public async Task Customers_reach_only_their_own_payments()
    {
        var payment = await PayOkAsync();
        var stranger = await factory.CreateCustomerClientAsync();

        await (await stranger.GetAsync($"{Url}/{payment.Id}")).AssertErrorAsync(404, "Payment not found");
        await (await stranger.PayAsync(_booking.Id)).AssertErrorAsync(404, "Booking not found");
        await (await _admin.PayAsync(_booking.Id)).AssertErrorAsync(404, "Booking not found");
        await (await _customer.SettleAsync(payment.Id, PaymentStatus.Paid)).AssertErrorAsync(403, "Forbidden");
        await (await factory.CreateClient().PayAsync(_booking.Id)).AssertErrorAsync(401, "Unauthorized");
        Assert.Equal(HttpStatusCode.OK, (await _admin.GetAsync($"{Url}/{payment.Id}")).StatusCode);

        Assert.Empty(await MineAsync(stranger, ""));
        Assert.Equal(payment, Assert.Single(await MineAsync(_customer, "?status=Pending")));
        Assert.Empty(await MineAsync(_customer, "?status=Paid"));

        static async Task<IReadOnlyList<PaymentDto>> MineAsync(HttpClient client, string query) =>
            (await (await client.GetAsync($"{Url}/my-payments{query}")).ReadDataAsync<PagedResult<PaymentDto>>()).Items;
    }

    [Fact]
    public async Task Invalid_payments_are_rejected()
    {
        await (await _customer.PostAsJsonAsync(Url, new { bookingId = _booking.Id }))
            .AssertErrorAsync(400, "Validation failed");
        await (await _customer.PayAsync(999_999)).AssertErrorAsync(404, "Booking not found");

        var payment = await PayOkAsync();
        await (await _customer.PayAsync(_booking.Id))
            .AssertErrorAsync(409, "The booking already has an active payment");
        await (await _admin.SettleAsync(payment.Id, PaymentStatus.Refunded)).AssertErrorAsync(400, "Validation failed");
        await (await _admin.SettleAsync(999_999, PaymentStatus.Paid)).AssertErrorAsync(404, "Payment not found");
    }

    [Fact]
    public async Task Parallel_payments_for_one_booking_create_one()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => _customer.PayAsync(_booking.Id)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await factory.WithDbAsync(db => db.Payments.CountAsync(p => p.BookingId == _booking.Id)));
    }

    [Fact]
    public async Task Parallel_decisions_on_one_payment_have_one_winner()
    {
        var payment = await PayOkAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(i =>
            _admin.SettleAsync(payment.Id, i % 2 == 0 ? PaymentStatus.Paid : PaymentStatus.Failed)));

        Assert.Single(responses, r => r.IsSuccessStatusCode);
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Cancelling_while_paying_never_leaves_an_active_payment()
    {
        for (var round = 0; round < 8; round++)
        {
            var booking = await _customer.BookOkAsync(_room.Id, CheckIn.AddDays(10));

            var responses = await Task.WhenAll(
                _customer.PayAsync(booking.Id), _customer.PatchAsync($"/api/v1/bookings/{booking.Id}/cancel"));

            Assert.True(responses[0].StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);
            Assert.Equal(HttpStatusCode.OK, responses[1].StatusCode);
            Assert.False(await factory.WithDbAsync(db => db.Payments.AnyAsync(p => p.BookingId == booking.Id
                && (p.StatusId == (int)PaymentStatus.Pending || p.StatusId == (int)PaymentStatus.Paid))));
        }
    }

    private async Task<PaymentDto> PayOkAsync(PaymentMethod method = PaymentMethod.Card)
    {
        var response = await _customer.PayAsync(_booking.Id, method);
        response.EnsureSuccessStatusCode();
        return await response.ReadDataAsync<PaymentDto>();
    }

    private async Task<BookingDto> GetBookingAsync() =>
        await (await _customer.GetAsync(BookingUrl)).ReadDataAsync<BookingDto>();
}
