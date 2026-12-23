namespace HotelBooking.Domain.Common;

/// <summary>The nights from CheckIn up to, but not including, CheckOut.</summary>
public readonly record struct StayPeriod(DateOnly CheckIn, DateOnly CheckOut)
{
    public const int MaxNights = 90;

    public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;

    public void EnsureValidLength()
    {
        if (Nights < 1)
        {
            throw new BusinessRuleException("Check-out must be after check-in");
        }
        if (Nights > MaxNights)
        {
            throw new BusinessRuleException($"A stay can't be longer than {MaxNights} nights");
        }
    }

    public void EnsureBookable(DateOnly today)
    {
        EnsureValidLength();
        if (CheckIn < today)
        {
            throw new BusinessRuleException("Check-in must not be in the past");
        }
    }
}
