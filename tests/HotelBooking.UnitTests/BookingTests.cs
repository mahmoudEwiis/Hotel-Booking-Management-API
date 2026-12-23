using HotelBooking.Domain.Common;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;

namespace HotelBooking.UnitTests;

public class BookingTests
{
    private static readonly DateOnly Today = new(2027, 1, 5);
    private static readonly DateTimeOffset Now = new(2027, 1, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Expired = Now.AddMinutes(30);
    private static readonly StayPeriod Stay = new(new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 13));

    private readonly Room _room = new() { Id = 7, RoomNumber = "101", Capacity = 2, PricePerNight = 100 };

    [Fact]
    public void New_booking_is_pending_and_priced_per_night()
    {
        var booking = NewBooking();

        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Equal((100m, 300m), (booking.PricePerNight, booking.TotalAmount));
        Assert.Equal(Now.AddMinutes(30), booking.ExpiresAt);
    }

    [Fact]
    public void Later_room_price_changes_do_not_affect_the_booking()
    {
        var booking = NewBooking();
        _room.PricePerNight = 500;

        booking.ChangeStay(_room, Stay with { CheckOut = Stay.CheckOut.AddDays(1) }, 2, Today, Now);

        Assert.Equal((100m, 400m), (booking.PricePerNight, booking.TotalAmount));
    }

    [Theory]
    [InlineData("2027-01-04", "2027-01-06")] // starts yesterday
    [InlineData("2027-01-10", "2027-01-10")] // no nights
    [InlineData("2027-01-10", "2027-01-09")] // ends before it starts
    [InlineData("2027-01-10", "2027-04-11")] // 91 nights
    public void Invalid_dates_are_rejected(string checkIn, string checkOut)
    {
        var stay = new StayPeriod(DateOnly.Parse(checkIn), DateOnly.Parse(checkOut));

        Assert.Throws<BusinessRuleException>(() => NewBooking(stay));
    }

    [Fact]
    public void Stay_can_start_today() => NewBooking(new StayPeriod(Today, Today.AddDays(1)));

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Guests_must_fit_the_room(int guests)
    {
        Assert.Throws<BusinessRuleException>(() => NewBooking(guests: guests));
    }

    [Fact]
    public void Confirming_removes_the_expiry()
    {
        var booking = NewBooking();

        booking.Confirm(Now);

        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Null(booking.ExpiresAt);
    }

    [Fact]
    public void Expired_booking_can_be_cancelled_but_not_confirmed_or_changed()
    {
        var booking = NewBooking();

        Assert.Throws<InvalidStateException>(() => booking.Confirm(Expired));
        Assert.Throws<InvalidStateException>(() => booking.ChangeStay(_room, Stay, 1, Today, Expired));
        booking.Cancel(Today, Expired, byAdmin: false);
    }

    [Fact]
    public void Completing_needs_a_confirmed_booking_and_the_check_out_date()
    {
        var booking = NewBooking();
        Assert.Throws<InvalidStateException>(() => booking.Complete(Stay.CheckOut));

        booking.Confirm(Now);
        Assert.Throws<InvalidStateException>(() => booking.Complete(Stay.CheckOut.AddDays(-1)));
        booking.Complete(Stay.CheckOut);

        Assert.Equal(BookingStatus.Completed, booking.Status);
    }

    [Fact]
    public void Customer_can_cancel_until_the_day_before_check_in_and_admin_later()
    {
        var booking = NewBooking();
        booking.Confirm(Now);

        Assert.Throws<InvalidStateException>(() => booking.Cancel(Stay.CheckIn, Now, byAdmin: false));
        booking.Cancel(Stay.CheckIn, Now, byAdmin: true);

        Assert.Equal((BookingStatus.Cancelled, Now), (booking.Status, booking.CancelledAt!.Value));
    }

    [Fact]
    public void Finished_bookings_never_change_again()
    {
        var cancelled = NewBooking();
        cancelled.Cancel(Today, Now, byAdmin: false);
        var completed = NewBooking();
        completed.Confirm(Now);
        completed.Complete(Stay.CheckOut);

        Assert.All([cancelled, completed], booking =>
        {
            Assert.Throws<InvalidStateException>(() => booking.Confirm(Now));
            Assert.Throws<InvalidStateException>(() => booking.Complete(Stay.CheckOut));
            Assert.Throws<InvalidStateException>(() => booking.Cancel(Today, Now, byAdmin: true));
            Assert.Throws<InvalidStateException>(() => booking.ChangeStay(_room, Stay, 1, Today, Now));
        });
    }

    [Fact]
    public void Ongoing_stay_can_be_extended_but_not_moved_or_ended_in_the_past()
    {
        var booking = NewBooking();
        booking.Confirm(Now);
        var secondDay = Stay.CheckIn.AddDays(1);

        booking.ChangeStay(_room, Stay with { CheckOut = Stay.CheckOut.AddDays(2) }, 2, secondDay, Now);

        Assert.Equal(500m, booking.TotalAmount);
        Assert.Throws<BusinessRuleException>(() => booking.ChangeStay(
            _room, Stay with { CheckIn = Stay.CheckIn.AddDays(-1) }, 2, secondDay, Now));
        Assert.Throws<BusinessRuleException>(() => booking.ChangeStay(
            _room, Stay with { CheckOut = secondDay }, 2, secondDay.AddDays(1), Now));
    }

    [Fact]
    public void Only_confirmed_and_unexpired_pending_bookings_hold_the_room()
    {
        var pending = NewBooking();
        var confirmed = NewBooking();
        confirmed.Confirm(Now);
        var cancelled = NewBooking();
        cancelled.Cancel(Today, Now, byAdmin: false);

        Assert.True(Holds(pending, Now));
        Assert.False(Holds(pending, Expired));
        Assert.True(Holds(confirmed, Expired));
        Assert.False(Holds(cancelled, Now));

        static bool Holds(Booking booking, DateTimeOffset now) => Booking.HoldsRoom(now).Compile()(booking);
    }

    private Booking NewBooking(StayPeriod? stay = null, int guests = 2) =>
        Booking.Create(_room, userId: 1, stay ?? Stay, guests, Today, Now, TimeSpan.FromMinutes(30));
}
