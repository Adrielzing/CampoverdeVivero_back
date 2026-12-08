using System.Net.Http.Json;
using System.Text.Json;
using Campoverde.Api.Filters;

namespace Campoverde.Tests.Integration;

public static class CatalogApiClient
{
    public const string Admin = "/api/v1/admin";

    public static Task<HttpResponseMessage> PostKeyedAsync(this HttpClient client, string url, object body, string? key = null)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        message.Headers.Add(IdempotentAttribute.HeaderName, key ?? Guid.NewGuid().ToString());
        return client.SendAsync(message);
    }

    public static async Task<JsonElement> DataAsync(this HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.GetProperty("data").Clone();
    }

    public static async Task<Guid> CreateCategoryAsync(this HttpClient client, string? name = null)
    {
        var response = await client.PostKeyedAsync($"{Admin}/categories", new { name = name ?? $"Cat {Guid.NewGuid():N}" });
        return (await response.DataAsync()).GetProperty("id").GetGuid();
    }

    public static async Task<JsonElement> CreateProductAsync(this HttpClient client, string? name = null)
    {
        var categoryId = await client.CreateCategoryAsync();
        var response = await client.PostKeyedAsync($"{Admin}/products", new
        {
            name = name ?? $"Planta {Guid.NewGuid():N}",
            description = "De prueba",
            categoryId,
            light = "Medium",
            watering = "Low",
        });
        return await response.DataAsync();
    }

    public static async Task<Guid> CreateVariantAsync(this HttpClient client, Guid? productId = null, string label = "Mediana")
    {
        var id = productId ?? (await client.CreateProductAsync()).GetProperty("id").GetGuid();
        var response = await client.PostKeyedAsync($"{Admin}/products/{id}/variants", new { label, potDiameterCm = 14, price = 8.50m });
        return (await response.DataAsync()).GetProperty("id").GetGuid();
    }

    public static Task<HttpResponseMessage> MoveStockAsync(
        this HttpClient client, Guid variantId, int quantity, string reason = "Intake", string? note = "prueba", string? key = null) =>
        client.PostKeyedAsync($"{Admin}/variants/{variantId}/stock-movements", new { quantity, reason, note }, key);
}
