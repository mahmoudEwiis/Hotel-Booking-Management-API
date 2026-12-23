using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using HotelBooking.Application.Auth;
using HotelBooking.Application.Common.Models;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HotelBooking.IntegrationTests;

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "API";
}

/// <summary>Runs the API against a real SQL Server database that is rebuilt from the migrations on every run.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string JwtKey = "integration-tests-signing-key-0123456789";
    public const string AdminEmail = "admin@example.com";
    public const string Password = "Passw0rd!";

    public TestClock Clock { get; } = new();

    private const string ConnectionString =
        @"Server=.\SQLEXPRESS;Database=HotelBooking_Tests;Trusted_Connection=True;TrustServerCertificate=True";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("SeedAdmin:Email", AdminEmail);
        builder.UseSetting("SeedAdmin:Password", Password);
        // The developer's own user secrets must not add demo data to the tests.
        builder.UseSetting("SeedDemo:Email", "");
        // All test clients share one address.
        builder.UseSetting("RateLimiting:AuthRequestsPerMinute", "100000");
        builder.ConfigureTestServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly);
            services.AddScoped<IValidator<StayRequest>, StayRequestValidator>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    public async Task InitializeAsync()
    {
        // Runs before the API starts, because the API seeds the admin account on startup.
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(ConnectionString).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

    public async Task<T> WithDbAsync<T>(Func<ApplicationDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>Registers a new customer and returns the email.</summary>
    public async Task<string> RegisterCustomerAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var response = await CreateClient().PostAsJsonAsync(
            "/api/v1/auth/register", new RegisterRequest("Test Customer", email, Password, null));
        response.EnsureSuccessStatusCode();
        return email;
    }

    public async Task<AuthTokens> LoginAsync(string email)
    {
        var response = await CreateClient().PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        response.EnsureSuccessStatusCode();
        return await response.ReadDataAsync<AuthTokens>();
    }

    public async Task<HttpClient> CreateAdminClientAsync() =>
        CreateClient((await LoginAsync(AdminEmail)).AccessToken);

    public async Task<HttpClient> CreateCustomerClientAsync() =>
        CreateClient((await LoginAsync(await RegisterCustomerAsync())).AccessToken);

    public HttpClient CreateClient(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }
}

public static class HttpResponseExtensions
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<T> ReadDataAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ApiResponse<T>>(Json))!.Data;

    /// <summary>Checks the status and the shared error format, and returns the body.</summary>
    public static async Task<JsonElement> AssertErrorAsync(
        this HttpResponseMessage response, int status, string message)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Equal(message, body.GetProperty("message").GetString());
        Assert.Equal(JsonValueKind.Array, body.GetProperty("errors").ValueKind);
        return body;
    }
}
