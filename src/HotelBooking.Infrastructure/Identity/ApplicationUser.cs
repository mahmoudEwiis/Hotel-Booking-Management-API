using Microsoft.AspNetCore.Identity;

namespace HotelBooking.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<int>
{
    public required string FullName { get; set; }
    public bool IsActive { get; set; } = true;
}
