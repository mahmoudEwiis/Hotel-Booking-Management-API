using System.Net.Http.Json;
using System.Text.Json;
using FluentValidation;
using HotelBooking.API.Swagger;
using Microsoft.Extensions.DependencyInjection;

namespace HotelBooking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class SwaggerTests(ApiFactory factory)
{
    [Fact]
    public async Task Every_request_body_has_an_example()
    {
        var document = await GetDocumentAsync();
        var schemas = document.GetProperty("components").GetProperty("schemas");

        var bodies = Operations(document)
            .Where(o => !o.Path.Contains("/probe/") && o.Operation.TryGetProperty("requestBody", out _))
            .Select(o => o.Operation.GetProperty("requestBody").GetProperty("content")
                .GetProperty("application/json").GetProperty("schema").GetRawText())
            .Select(schema => schema.Split('/')[^1].TrimEnd('"', '}', ']', ' ', '\r', '\n'))
            .Distinct()
            .ToList();

        Assert.Equal(RequestExamples.All().Count, bodies.Count);
        Assert.All(bodies, name => Assert.True(schemas.GetProperty(name).TryGetProperty("example", out _), name));
    }

    [Fact]
    public async Task Examples_pass_validation()
    {
        await using var scope = factory.Services.CreateAsyncScope();

        foreach (var (type, example) in RequestExamples.All())
        {
            var validator = (IValidator)scope.ServiceProvider.GetRequiredService(
                typeof(IValidator<>).MakeGenericType(type));
            var result = await validator.ValidateAsync(new ValidationContext<object>(example));
            Assert.True(result.IsValid, $"{type.Name}: {result}");
        }
    }

    [Fact]
    public async Task Every_endpoint_has_a_summary()
    {
        var missing = Operations(await GetDocumentAsync())
            .Where(o => !o.Path.Contains("probe") && !o.Operation.TryGetProperty("summary", out _))
            .Select(o => o.Path);

        Assert.Empty(missing);
    }

    private async Task<JsonElement> GetDocumentAsync() =>
        await factory.CreateClient().GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");

    private static IEnumerable<(string Path, JsonElement Operation)> Operations(JsonElement document) =>
        document.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(o => (path.Name, o.Value)));
}
