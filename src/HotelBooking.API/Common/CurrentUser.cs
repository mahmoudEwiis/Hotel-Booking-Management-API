using HotelBooking.Application.Common;
using HotelBooking.Application.Common.Exceptions;
using HotelBooking.Application.Common.Interfaces;
using HotelBooking.Infrastructure.Identity;

namespace HotelBooking.API.Common;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public int Id => int.TryParse(accessor.HttpContext?.User.FindFirst(AppClaims.UserId)?.Value, out var id)
        ? id
        : throw new UnauthorizedException("Authentication is required");

    public bool IsAdmin => accessor.HttpContext?.User.IsInRole(Roles.Admin) ?? false;
}
