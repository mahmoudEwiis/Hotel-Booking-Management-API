using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace HotelBooking.Application.Bookings;

public sealed class BookingOptions
{
    public const string SectionName = "Booking";

    /// <summary>How long a new booking holds the room while it waits for payment.</summary>
    [Range(1, 1440)]
    public int HoldMinutes { get; set; } = 30;

    /// <summary>The time zone that decides what "today" is at the hotels.</summary>
    [Required]
    public string TimeZone { get; set; } = "Africa/Cairo";
}

public sealed class BusinessClock(TimeProvider clock, IOptions<BookingOptions> options)
{
    private readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);

    public DateTimeOffset Now => clock.GetUtcNow();
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Now, _timeZone).DateTime);
    public TimeSpan HoldTime { get; } = TimeSpan.FromMinutes(options.Value.HoldMinutes);
}
