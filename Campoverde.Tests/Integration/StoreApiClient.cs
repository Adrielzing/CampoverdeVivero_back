using System.Net.Http.Json;
using System.Text.Json;
using Campoverde.Api.Filters;
using Campoverde.Domain.Constants;
using static Campoverde.Tests.Integration.CatalogApiClient;

namespace Campoverde.Tests.Integration;

/// <summary>Una planta publicada con un tamaño de 8.50 y el stock pedido.</summary>
public sealed record Listed(Guid ProductId, string Slug, string Name, Guid CategoryId, Guid VariantId);

public static class StoreApiClient
{
    public const string Store = "/api/v1/store";
    public const string Orders = "/api/v1/admin/orders";

    public static async Task<Listed> PublishAsync(this ApiFactory factory, int stock = 10)
    {
        var editor = (await factory.SignInAsync(RoleConstants.CatalogEditor)).Client;
        var product = await editor.CreateProductAsync();
        var id = product.GetProperty("id").GetGuid();
        var variantId = await editor.CreateVariantAsync(id);
        if (stock > 0)
        {
            (await editor.MoveStockAsync(variantId, stock)).EnsureSuccessStatusCode();
        }

        (await editor.PutAsJsonAsync($"{Admin}/products/{id}/active", new { isActive = true })).EnsureSuccessStatusCode();
        var detail = await (await editor.GetAsync($"{Admin}/products/{id}")).DataAsync();
        return new Listed(
            id, product.GetProperty("slug").GetString()!, product.GetProperty("name").GetString()!,
            detail.GetProperty("categoryId").GetGuid(), variantId);
    }

    public static object Line(Guid variantId, int quantity = 1, decimal price = 8.50m) =>
        new { variantId, quantity, expectedPrice = price };

    public static object OrderBody(params object[] items) =>
        new { items, customerName = "María Pérez", delivery = "Delivery", sector = "La Alborada" };

    /// <summary>Cada envío usa una IP distinta salvo que se indique, para no chocar con el límite.</summary>
    public static Task<HttpResponseMessage> SendOrderAsync(this ApiFactory factory, object body, string? key = null, string? ip = null)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, $"{Store}/orders") { Content = JsonContent.Create(body) };
        message.Headers.Add(IdempotentAttribute.HeaderName, key ?? Guid.NewGuid().ToString());
        message.Headers.Add(ApiFactory.RemoteIpHeader, ip ?? $"10.{Random.Shared.Next(20, 250)}.{Random.Shared.Next(250)}.{Random.Shared.Next(1, 250)}");
        return factory.SecureClient().SendAsync(message);
    }

    public static async Task<(Guid Id, string Code, string Key)> PlaceOrderAsync(this ApiFactory factory, Guid variantId, int quantity = 1)
    {
        var data = await (await factory.SendOrderAsync(OrderBody(Line(variantId, quantity)))).DataAsync();
        var code = data.GetProperty("code").GetString()!;
        var number = long.Parse(code[3..]);
        var id = await factory.WithDbAsync(db => Task.FromResult(db.Orders.Where(o => o.Number == number).Select(o => o.Id).Single()));
        return (id, code, data.GetProperty("trackingKey").GetString()!);
    }

    public static Task<HttpResponseMessage> ActAsync(this HttpClient client, Guid orderId, string action, string? key = null) =>
        client.PostKeyedAsync($"{Orders}/{orderId}/{action}", new { }, key);

    public static async Task<JsonElement> PublicAsync(this ApiFactory factory, string path) =>
        await (await factory.SecureClient().GetAsync($"{Store}/{path}")).DataAsync();
}
