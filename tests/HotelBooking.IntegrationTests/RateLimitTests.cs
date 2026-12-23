using System.Net;
using System.Net.Http.Json;
using HotelBooking.Application.Auth;
using Microsoft.AspNetCore.Hosting;

namespace HotelBooking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class RateLimitTests(ApiFactory factory)
{
    [Fact]
    public async Task Login_and_register_share_a_limit_and_other_endpoints_have_none()
    {
        await using var limited = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("RateLimiting:AuthRequestsPerMinute", "3"));
        var client = limited.CreateClient();
        var login = new LoginRequest("nobody@example.com", "wrong");

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await client.PostAsJsonAsync("/api/v1/auth/login", login)).StatusCode);
        }

        var rejected = await client.PostAsJsonAsync("/api/v1/auth/login", login);
        await rejected.AssertErrorAsync(429, "Too Many Requests");
        Assert.InRange(rejected.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
        await (await client.PostAsJsonAsync("/api/v1/auth/register", login)).AssertErrorAsync(429, "Too Many Requests");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/hotels")).StatusCode);
    }
}
