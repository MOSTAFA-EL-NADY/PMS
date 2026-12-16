using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Uploaded media is served only to signed-in users of the owning tenant: anonymous → 401,
/// another tenant → 404 (indistinguishable from a missing file), owner → 200, crafted paths → 400.
/// </summary>
public class MediaFileTests : IClassFixture<CustomWebApplicationFactory>
{
    // Smallest valid PNG (1×1, transparent) — enough for a real upload round-trip.
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    private readonly CustomWebApplicationFactory _factory;

    public MediaFileTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Owner_GetsTheUploadedBytes_PrivatelyCached()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var media = await UploadAsync(client);

        var response = await client.GetAsync(media.Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png, await response.Content.ReadAsByteArrayAsync());
        Assert.True(response.Headers.CacheControl?.Private);
        Assert.Contains("nosniff", response.Headers.GetValues("X-Content-Type-Options"));
    }

    [Fact]
    public async Task Anonymous_Gets401()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var media = await UploadAsync(client);

        var response = await _factory.CreateClient().GetAsync(media.Url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AnotherTenant_Gets404_EvenWithTheExactUrl()
    {
        var (owner, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var media = await UploadAsync(owner);
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var response = await other.GetAsync(media.Url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.Media.NotFound, await ErrorCodeAsync(response));
    }

    [Fact]
    public async Task AnotherTenant_CannotReachItByPuttingItsOwnTenantIdInThePath()
    {
        var (owner, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var media = await UploadAsync(owner);
        var (other, otherAuth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        // Same file name, but under the caller's own tenant segment: no such row/file for them.
        var segments = media.Url.Split('/');
        segments[3] = otherAuth.User.TenantId.ToString();
        var response = await other.GetAsync(string.Join('/', segments));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeletedMedia_IsNoLongerServed()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var media = await UploadAsync(client);

        (await client.DeleteAsync($"/api/product/media/{media.Id}")).EnsureSuccessStatusCode();
        var response = await client.GetAsync(media.Url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("..%2F..%2Fappsettings.json")]
    [InlineData("..%5C..%5Cappsettings.json")]
    [InlineData("appsettings.json")]
    [InlineData("0123456789abcdef0123456789abcdef.png.exe")]
    [InlineData("0123456789ABCDEF0123456789ABCDEF.png")]
    public async Task CraftedFileNames_AreRejectedBeforeTouchingTheDisk(string fileName)
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var response = await client.GetAsync($"/uploads/products/{auth.User.TenantId}/{fileName}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.Media.InvalidPath, await ErrorCodeAsync(response));
    }

    [Fact]
    public async Task TraversalOutOfTheRoute_NeverReachesAFile()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        // Unencoded dot-segments are normalised away by the client/router: the request lands on a
        // path that matches no media route, so nothing is served.
        var response = await client.GetAsync($"/uploads/products/{auth.User.TenantId}/../../../appsettings.json");

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<ProductMediaDto> UploadAsync(HttpClient client)
    {
        var category = $"Media {Guid.NewGuid():N}"[..14];
        (await client.PostAsJsonAsync("/api/category", new { name = category })).EnsureSuccessStatusCode();
        var create = await client.PostAsJsonAsync("/api/product", new SaveProductRequest
        {
            Name = "Pictured Tee", Category = category, Sku = $"PIC-{Guid.NewGuid():N}"[..12],
            Price = 10, Cost = 4, Status = "active"
        });
        create.EnsureSuccessStatusCode();
        var productId = (await create.Content.ReadFromJsonAsync<ApiResponse<Guid>>())!.Data;

        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Png);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "photo.png");
        var upload = await client.PostAsync($"/api/product/{productId}/media", form);
        upload.EnsureSuccessStatusCode();
        return (await upload.Content.ReadFromJsonAsync<ApiResponse<ProductMediaDto>>())!.Data!;
    }

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())?.Errors is [var first, ..] ? first.Code : null;
}
