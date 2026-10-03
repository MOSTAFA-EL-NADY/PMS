using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// The API sends translatable codes, never user-facing text: every failure carries an
/// ErrorCodes value (+ params/field) and an English DevMessage for debugging only.
/// </summary>
public class ErrorContractTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ErrorContractTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task BusinessRule_ReturnsCodeWithParams()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await client.PostAsJsonAsync("/api/category", new { name = "Tops" });

        var first = await client.PostAsJsonAsync("/api/product", NewProduct("First Tee", "DUP-001"));
        first.EnsureSuccessStatusCode();

        var second = await client.PostAsJsonAsync("/api/product", NewProduct("Second Tee", "DUP-001"));

        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        var error = Assert.Single((await ReadErrorsAsync(second)));
        Assert.Equal(ErrorCodes.Product.SkuTaken, error.Code);
        Assert.Equal("DUP-001", Param(error, "sku").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.DevMessage));
    }

    [Fact]
    public async Task BuiltInValidators_MapToGenericCodes_WithFieldAndParams()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = new string('x', 201),
            Email = "",
            Password = "Password1!",
            CurrencyCode = "USD"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ReadErrorsAsync(response);

        Assert.Contains(errors, e => e.Code == ErrorCodes.Validation.Required && e.Field == "email");
        var maxLength = Assert.Single(errors, e => e.Code == ErrorCodes.Validation.MaxLength);
        Assert.Equal("organizationName", maxLength.Field);
        Assert.Equal(200, Param(maxLength, "maxLength").GetInt32());
        // The submitted value is never echoed back (it could be a password).
        Assert.All(errors, e => Assert.False(e.Params?.ContainsKey("propertyValue") ?? false));
    }

    [Fact]
    public async Task MalformedBody_ReturnsMalformedRequestCode()
    {
        var client = _factory.CreateClient();
        var body = new StringContent("""{ "email": 123, "password": "x" }""", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/auth/login", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.All(await ReadErrorsAsync(response), e => Assert.Equal(ErrorCodes.Common.MalformedRequest, e.Code));
    }

    [Fact]
    public async Task MissingResource_Returns404WithCode()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var response = await client.GetAsync($"/api/product/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.Product.NotFound, Assert.Single(await ReadErrorsAsync(response)).Code);
    }

    [Fact]
    public async Task WrongPassword_ReturnsInvalidCredentialsCode()
    {
        var (_, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = auth.User.Email, Password = "WrongPassword!" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.Auth.InvalidCredentials, Assert.Single(await ReadErrorsAsync(response)).Code);
    }

    private static SaveProductRequest NewProduct(string name, string sku) => new()
    {
        Name = name, Category = "Tops", Sku = sku, Price = 20, Cost = 8, Status = "active"
    };

    private static async Task<IReadOnlyList<ApiError>> ReadErrorsAsync(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(payload);
        Assert.False(payload!.Success);
        Assert.NotNull(payload.Errors);
        Assert.NotEmpty(payload.Errors!);
        return payload.Errors!;
    }

    private static JsonElement Param(ApiError error, string key)
    {
        Assert.NotNull(error.Params);
        Assert.True(error.Params!.TryGetValue(key, out var value), $"Missing param '{key}'.");
        return Assert.IsType<JsonElement>(value);
    }
}
