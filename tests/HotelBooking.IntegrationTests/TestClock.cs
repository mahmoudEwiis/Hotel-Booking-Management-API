namespace HotelBooking.IntegrationTests;

/// <summary>The real clock, moved forward while a test needs to be in the future.</summary>
public sealed class TestClock : TimeProvider
{
    private TimeSpan _offset;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _offset;

    public IDisposable MoveForward(TimeSpan offset)
    {
        _offset = offset;
        return new Reset(this);
    }

    private sealed class Reset(TestClock clock) : IDisposable
    {
        public void Dispose() => clock._offset = TimeSpan.Zero;
    }
}
