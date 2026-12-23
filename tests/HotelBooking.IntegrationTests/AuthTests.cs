using System.Net;
using System.Net.Http.Json;
using HotelBooking.Application.Auth;
using HotelBooking.Application.Common;
using HotelBooking.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HotelBooking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Register_ignores_a_role_sent_by_the_client()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            fullName = "Sneaky",
            email = $"{Guid.NewGuid():N}@example.com",
            password = ApiFactory.Password,
            role = Roles.Admin,
            roles = new[] { Roles.Admin }
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var profile = await response.ReadDataAsync<UserProfile>();
        Assert.Equal([Roles.Customer], profile.Roles);
    }

    [Fact]
    public async Task Register_with_a_used_email_conflicts()
    {
        var email = await factory.RegisterCustomerAsync();

        var response = await RegisterAsync(email.ToUpperInvariant(), ApiFactory.Password);

        await response.AssertErrorAsync(409, "Email is already registered");
    }

    [Fact]
    public async Task Concurrent_registrations_create_one_account()
    {
        var email = $"{Guid.NewGuid():N}@example.com";

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => RegisterAsync(email, ApiFactory.Password)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData("not-an-email", ApiFactory.Password, "Email")]
    [InlineData("weak@example.com", "password", "Password")]
    public async Task Register_reports_the_invalid_field(string email, string password, string field)
    {
        var body = await (await RegisterAsync(email, password)).AssertErrorAsync(400, "Validation failed");

        Assert.All(body.GetProperty("errors").EnumerateArray(),
            error => Assert.Equal(field, error.GetProperty("field").GetString()));
    }

    [Fact]
    public async Task Password_and_refresh_token_are_not_stored_in_plain_text()
    {
        var email = await factory.RegisterCustomerAsync();
        var tokens = await factory.LoginAsync(email);

        var user = await factory.WithDbAsync(db => db.Users.SingleAsync(u => u.Email == email));
        var stored = await factory.WithDbAsync(db => db.RefreshTokens.SingleAsync(t => t.UserId == user.Id));

        Assert.DoesNotContain(ApiFactory.Password, user.PasswordHash);
        Assert.NotEqual(tokens.RefreshToken, stored.TokenHash);
    }

    [Fact]
    public async Task Login_gives_the_same_error_for_unknown_email_and_wrong_password()
    {
        var email = await factory.RegisterCustomerAsync();

        await (await LoginAsync(email, "Wrong-pass1")).AssertErrorAsync(401, "Invalid email or password");
        await (await LoginAsync("nobody@example.com", "Wrong-pass1"))
            .AssertErrorAsync(401, "Invalid email or password");
    }

    [Fact]
    public async Task Account_locks_after_five_wrong_passwords()
    {
        var email = await factory.RegisterCustomerAsync();
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(email, "Wrong-pass1");
        }

        await (await LoginAsync(email, ApiFactory.Password)).AssertErrorAsync(401, "Invalid email or password");
    }

    [Fact]
    public async Task Deactivated_user_can_neither_log_in_nor_refresh()
    {
        var email = await factory.RegisterCustomerAsync();
        var tokens = await factory.LoginAsync(email);
        await factory.WithDbAsync(db => db.Users.Where(u => u.Email == email)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.IsActive, false)));

        await (await LoginAsync(email, ApiFactory.Password)).AssertErrorAsync(401, "Invalid email or password");
        await (await RefreshAsync(tokens)).AssertErrorAsync(401, "Invalid refresh token");
    }

    [Fact]
    public async Task Endpoints_need_a_token_by_default()
    {
        await (await _client.GetAsync("/api/v1/protectedprobe/default")).AssertErrorAsync(401, "Unauthorized");
        await (await _client.GetAsync("/api/v1/auth/profile")).AssertErrorAsync(401, "Unauthorized");
    }

    [Fact]
    public async Task Admin_endpoint_rejects_customers_and_accepts_admins()
    {
        var customer = await factory.LoginAsync(await factory.RegisterCustomerAsync());
        var admin = await factory.LoginAsync(ApiFactory.AdminEmail);

        await (await factory.CreateClient(customer.AccessToken).GetAsync("/api/v1/protectedprobe/admin"))
            .AssertErrorAsync(403, "Forbidden");
        var allowed = await factory.CreateClient(admin.AccessToken).GetAsync("/api/v1/protectedprobe/admin");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Expired_or_forged_access_token_is_rejected()
    {
        var valid = CreateToken(ApiFactory.JwtKey, DateTimeOffset.UtcNow);
        var expired = CreateToken(ApiFactory.JwtKey, DateTimeOffset.UtcNow.AddHours(-1));
        var forged = CreateToken("some-other-key-that-is-long-enough-0123", DateTimeOffset.UtcNow);

        Assert.Equal(HttpStatusCode.OK, await StatusWith(valid));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusWith(expired));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusWith(forged));

        async Task<HttpStatusCode> StatusWith(string token) =>
            (await factory.CreateClient(token).GetAsync("/api/v1/protectedprobe/admin")).StatusCode;

        static string CreateToken(string key, DateTimeOffset now) =>
            new TokenGenerator(Options.Create(new JwtOptions
            {
                Issuer = "HotelBooking.API",
                Audience = "HotelBooking.Client",
                Key = key
            })).CreateAccessToken(1, [Roles.Admin], now).Token;
    }

    [Fact]
    public async Task Refresh_returns_a_working_new_pair()
    {
        var first = await factory.LoginAsync(await factory.RegisterCustomerAsync());

        var second = await (await RefreshAsync(first)).ReadDataAsync<AuthTokens>();

        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        var profile = await factory.CreateClient(second.AccessToken).GetAsync("/api/v1/auth/profile");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
    }

    [Fact]
    public async Task Reusing_a_refresh_token_ends_every_session_of_that_user_only()
    {
        var email = await factory.RegisterCustomerAsync();
        var first = await factory.LoginAsync(email);
        var otherDevice = await factory.LoginAsync(email);
        var otherUser = await factory.LoginAsync(await factory.RegisterCustomerAsync());
        var second = await (await RefreshAsync(first)).ReadDataAsync<AuthTokens>();

        await (await RefreshAsync(first)).AssertErrorAsync(401, "Invalid refresh token");

        await (await RefreshAsync(second)).AssertErrorAsync(401, "Invalid refresh token");
        await (await RefreshAsync(otherDevice)).AssertErrorAsync(401, "Invalid refresh token");
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(otherUser)).StatusCode);
    }

    [Fact]
    public async Task Concurrent_refreshes_accept_the_token_once()
    {
        var tokens = await factory.LoginAsync(await factory.RegisterCustomerAsync());

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => RefreshAsync(tokens)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));
    }

    [Fact]
    public async Task Expired_refresh_token_is_rejected()
    {
        var tokens = await factory.LoginAsync(await factory.RegisterCustomerAsync());
        var hash = TokenGenerator.Hash(tokens.RefreshToken);
        await factory.WithDbAsync(db => db.RefreshTokens.Where(t => t.TokenHash == hash)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1))));

        await (await RefreshAsync(tokens)).AssertErrorAsync(401, "Invalid refresh token");
    }

    [Fact]
    public async Task Logout_revokes_only_the_callers_own_token()
    {
        var mine = await factory.LoginAsync(await factory.RegisterCustomerAsync());
        var theirs = await factory.LoginAsync(await factory.RegisterCustomerAsync());
        var client = factory.CreateClient(mine.AccessToken);

        await client.PostAsJsonAsync("/api/v1/auth/logout", new RefreshTokenRequest(theirs.RefreshToken));
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/logout", new RefreshTokenRequest(mine.RefreshToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await (await RefreshAsync(mine)).AssertErrorAsync(401, "Invalid refresh token");
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(theirs)).StatusCode);
    }

    [Fact]
    public async Task Update_profile_changes_the_details_but_not_the_role()
    {
        var tokens = await factory.LoginAsync(await factory.RegisterCustomerAsync());
        var client = factory.CreateClient(tokens.AccessToken);

        var response = await client.PutAsJsonAsync("/api/v1/auth/profile",
            new { fullName = "New Name", phoneNumber = "+201000000000", roles = new[] { Roles.Admin } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await (await client.GetAsync("/api/v1/auth/profile")).ReadDataAsync<UserProfile>();
        Assert.Equal("New Name", profile.FullName);
        Assert.Equal("+201000000000", profile.PhoneNumber);
        Assert.Equal([Roles.Customer], profile.Roles);
    }

    private Task<HttpResponseMessage> RegisterAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Test", email, password, null));

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));

    private Task<HttpResponseMessage> RefreshAsync(AuthTokens tokens) =>
        _client.PostAsJsonAsync("/api/v1/auth/refresh-token", new RefreshTokenRequest(tokens.RefreshToken));
}
