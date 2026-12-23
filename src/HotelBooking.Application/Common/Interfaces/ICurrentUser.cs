namespace HotelBooking.Application.Common.Interfaces;

public interface ICurrentUser
{
    /// <summary>Id of the signed-in user. Throws when the request is anonymous.</summary>
    int Id { get; }

    /// <summary>False when the request is anonymous.</summary>
    bool IsAdmin { get; }
}
