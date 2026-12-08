using System.Net;
using System.Net.Http.Headers;
using Campoverde.Api.Filters;
using Campoverde.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using static Campoverde.Tests.Integration.CatalogApiClient;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class ImageTests(ApiFactory factory)
{
    // Firma PNG seguida de relleno: basta para la verificación por contenido.
    private static byte[] Png(int size = 64)
    {
        var bytes = new byte[size];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
        Random.Shared.NextBytes(bytes.AsSpan(8, Math.Min(16, size - 8)));
        return bytes;
    }

    private async Task<(HttpClient Client, Guid ProductId)> ArrangeAsync()
    {
        var client = (await factory.SignInAsync(RoleConstants.CatalogEditor)).Client;
        return (client, (await client.CreateProductAsync()).GetProperty("id").GetGuid());
    }

    private static Task<HttpResponseMessage> UploadAsync(
        HttpClient client, Guid productId, byte[] content, string fileName = "foto.png", string? key = null)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var form = new MultipartFormDataContent { { file, "file", fileName }, { new StringContent("Helecho en maceta"), "alt" } };
        var message = new HttpRequestMessage(HttpMethod.Post, $"{Admin}/products/{productId}/images") { Content = form };
        message.Headers.Add(IdempotentAttribute.HeaderName, key ?? Guid.NewGuid().ToString());
        return client.SendAsync(message);
    }

    private Task<int> ImagesAsync(Guid productId) =>
        factory.WithDbAsync(db => db.ProductImages.CountAsync(i => i.ProductId == productId && !i.IsDeleted));

    private int FilesOnDisk() => Directory.Exists(factory.StoragePath) ? Directory.GetFiles(factory.StoragePath).Length : 0;

    [Fact]
    public async Task Upload_ValidPng_IsServedWithAServerGeneratedName()
    {
        var (client, productId) = await ArrangeAsync();
        var content = Png();

        var image = await (await UploadAsync(client, productId, content, "../../etc/mi foto.png")).DataAsync();

        var url = image.GetProperty("url").GetString()!;
        Assert.Matches("^/files/[0-9a-f]{32}\\.png$", url);
        var served = await factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal("image/png", served.Content.Headers.ContentType!.MediaType);
        Assert.Equal(content, await served.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("jpg")]
    [InlineData("png")]
    public async Task Upload_TextDisguisedAsImage_Returns400(string extension)
    {
        var (client, productId) = await ArrangeAsync();

        var response = await UploadAsync(client, productId, "<script>alert(1)</script>"u8.ToArray(), $"foto.{extension}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Image.InvalidFormat", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Upload_Over3Mb_Returns400()
    {
        var (client, productId) = await ArrangeAsync();

        var response = await UploadAsync(client, productId, Png(3 * 1024 * 1024 + 1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Image.TooLarge", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Upload_SeventhImage_Returns409_AndWritesNoFile()
    {
        var (client, productId) = await ArrangeAsync();
        for (var i = 0; i < 6; i++)
        {
            await (await UploadAsync(client, productId, Png())).DataAsync();
        }

        var before = FilesOnDisk();

        var seventh = await UploadAsync(client, productId, Png());

        Assert.Equal(HttpStatusCode.Conflict, seventh.StatusCode);
        Assert.Equal(before, FilesOnDisk());
    }

    [Fact]
    public async Task Upload_SameKeyTwice_StoresOneFile()
    {
        var (client, productId) = await ArrangeAsync();
        var key = Guid.NewGuid().ToString();
        var content = Png();
        var before = FilesOnDisk();

        await UploadAsync(client, productId, content, key: key);
        var second = await UploadAsync(client, productId, content, key: key);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(1, await ImagesAsync(productId));
        Assert.Equal(before + 1, FilesOnDisk());
    }

    [Fact]
    public async Task Delete_And_Reorder_ChangeWhatTheProductShows()
    {
        var (client, productId) = await ArrangeAsync();
        var first = (await (await UploadAsync(client, productId, Png())).DataAsync()).GetProperty("id").GetGuid();
        var second = (await (await UploadAsync(client, productId, Png())).DataAsync()).GetProperty("id").GetGuid();

        var reorder = await client.PutAsync($"{Admin}/products/{productId}/images/order",
            System.Net.Http.Json.JsonContent.Create(new { imageIds = new[] { second, first } }));
        Assert.Equal(HttpStatusCode.OK, reorder.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"{Admin}/products/{productId}/images/{second}")).StatusCode);

        var product = await (await client.GetAsync($"{Admin}/products/{productId}")).DataAsync();
        Assert.Equal(first, Assert.Single(product.GetProperty("images").EnumerateArray()).GetProperty("id").GetGuid());
    }
}
