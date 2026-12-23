using System.Net;
using System.Net.Http.Json;
using HotelBooking.Application.Bookings;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.IntegrationTests;

/// <summary>Real parallel requests against real SQL Server locks.</summary>
[Collection(ApiCollection.Name)]
public class BookingConcurrencyTests(ApiFactory factory) : IAsyncLifetime
{
    private static readonly DateOnly CheckIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);

    private HttpClient _admin = null!;
    private HttpClient[] _customers = null!;
    private RoomDetails _room = null!;

    public async Task InitializeAsync()
    {
        _admin = await factory.CreateAdminClientAsync();
        _customers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => factory.CreateCustomerClientAsync()));
        _room = await _admin.CreateRoomAsync((await _admin.CreateHotelAsync()).Id);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Twenty_requests_for_the_same_room_and_dates_create_one_booking()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Customer(i).BookAsync(_room.Id, CheckIn)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await BookingsAsync());
    }

    [Fact]
    public async Task Different_overlapping_dates_never_end_up_overlapping()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(i =>
            Customer(i).BookAsync(_room.Id, CheckIn.AddDays(i % 7), nights: 2 + i % 3)));

        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict));
        var saved = (await BookingsAsync()).OrderBy(b => b.CheckIn).ToList();
        Assert.Equal(responses.Count(r => r.StatusCode == HttpStatusCode.Created), saved.Count);
        Assert.All(saved.Zip(saved.Skip(1)), pair => Assert.True(pair.First.CheckOut <= pair.Second.CheckIn));
    }

    [Fact]
    public async Task Different_rooms_are_all_booked()
    {
        var rooms = new List<RoomDetails>();
        for (var i = 0; i < 10; i++)
        {
            rooms.Add(await _admin.CreateRoomAsync(_room.HotelId));
        }

        var responses = await Task.WhenAll(rooms.Select((room, i) => Customer(i).BookAsync(room.Id, CheckIn)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
    }

    [Fact]
    public async Task Moving_and_booking_at_once_cannot_take_the_same_nights()
    {
        var booking = await Customer(0).BookOkAsync(_room.Id, CheckIn);
        var target = CheckIn.AddDays(10);

        var move = _admin.PutAsJsonAsync($"/api/v1/bookings/{booking.Id}",
            new UpdateBookingRequest(target, target.AddDays(3), 2));
        var responses = await Task.WhenAll([move, .. Enumerable.Range(0, 9).Select(i => Customer(i).BookAsync(_room.Id, target))]);

        Assert.Single(responses, r => r.IsSuccessStatusCode);
        Assert.Single(await BookingsAsync(), b => b.CheckIn == target);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Deactivating_and_booking_at_once_cannot_both_succeed(bool wholeHotel)
    {
        for (var round = 0; round < 8; round++)
        {
            var room = await _admin.CreateRoomAsync((await _admin.CreateHotelAsync()).Id);
            var url = wholeHotel ? $"/api/v1/hotels/{room.HotelId}" : $"/api/v1/rooms/{room.Id}";

            var book = Customer(round).BookAsync(room.Id, CheckIn);
            var delete = _admin.DeleteAsync(url);
            await Task.WhenAll(book, delete);

            var outcome = ((await book).StatusCode, (await delete).StatusCode);
            Assert.True(
                outcome is (HttpStatusCode.Created, HttpStatusCode.Conflict)
                    or (HttpStatusCode.NotFound, HttpStatusCode.NoContent),
                outcome.ToString());
        }
    }

    private HttpClient Customer(int i) => _customers[i % _customers.Length];

    private Task<List<Booking>> BookingsAsync() =>
        factory.WithDbAsync(db => db.Bookings.AsNoTracking().Where(b => b.RoomId == _room.Id).ToListAsync());
}
