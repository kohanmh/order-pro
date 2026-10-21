using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Json;

namespace OrderPro.Modules.Assistant.Infrastructure.Ordering;

internal sealed class HttpAssistantOrderingClient(HttpClient httpClient) : IAssistantOrderingClient
{
    public async Task<Result<string>> GetCartAsync(string bearer, Guid storeId, CancellationToken cancellationToken)
    {
        Result<string> listed = await SendAsync(
            HttpMethod.Get,
            $"v1/ordering/carts?storeId={storeId}",
            bearer,
            null,
            cancellationToken);
        if (listed.IsFailure)
        {
            return listed;
        }

        return NormalizeCartJson(listed.Value);
    }

    public async Task<Result<string>> AddProductsAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<(Guid ProductId, int Quantity)> lines,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        var payload = new
        {
            customerId,
            storeId,
            lines = lines.Select(line => new
            {
                productId = line.ProductId,
                quantity = Math.Max(1, line.Quantity)
            }),
            idempotencyKey
        };
        Result<string> posted = await SendAsync(
            HttpMethod.Post,
            "v1/ordering/carts/add-products",
            bearer,
            JsonSerializer.Serialize(payload, AssistantJson.Web),
            cancellationToken);
        if (posted.IsFailure)
        {
            return posted;
        }

        try
        {
            return NormalizeAddJson(posted.Value);
        }
        catch (JsonException)
        {
            return posted.Value;
        }
    }

    public async Task<Result<string>> RemoveFromCartAsync(
        string bearer,
        Guid storeId,
        Guid productId,
        CancellationToken cancellationToken)
    {
        Result<string> listed = await SendAsync(
            HttpMethod.Get,
            $"v1/ordering/carts?storeId={storeId}",
            bearer,
            null,
            cancellationToken);
        if (listed.IsFailure)
        {
            return listed;
        }

        if (!TryFindCartItem(listed.Value, productId, out Guid cartId, out Guid itemId))
        {
            return JsonSerializer.Serialize(
                new { success = false, error = "not_in_cart", productId },
                AssistantJson.Web);
        }

        string key = Guid.NewGuid().ToString("N");
        return await SendAsync(
            HttpMethod.Delete,
            $"v1/ordering/carts/{cartId}/items/{itemId}?key={key}",
            bearer,
            null,
            cancellationToken);
    }

    public Task<Result<string>> GetRecentOrdersAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        int limit,
        CancellationToken cancellationToken) =>
        SendAsync(
            HttpMethod.Get,
            $"v1/ordering/orders?customerId={customerId}&storeId={storeId}&pageSize={Math.Clamp(limit, 1, 20)}",
            bearer,
            null,
            cancellationToken);

    internal static string NormalizeAddJson(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        JsonElement root = Unwrap(document.RootElement);
        bool addedAny = HasArrayItems(root, "added") || HasArrayItems(root, "Added");
        Guid? cartId = ReadGuid(root, "cartId") ?? ReadGuid(root, "CartId");
        bool skipped = HasArrayItems(root, "skipped") || HasArrayItems(root, "Skipped");
        JsonElement snapshot = JsonSerializer.Deserialize<JsonElement>(root.GetRawText());
        return JsonSerializer.Serialize(
            new
            {
                success = addedAny,
                cartId,
                added = addedAny,
                skipped,
                result = snapshot
            },
            AssistantJson.Web);
    }

    internal static string NormalizeCartJson(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        JsonElement root = Unwrap(document.RootElement);
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root.GetArrayLength() == 0 ? """{"items":[]}""" : root[0].GetRawText();
        }

        return root.GetRawText();
    }

    internal static bool TryFindCartItem(string payload, Guid productId, out Guid cartId, out Guid itemId)
    {
        cartId = Guid.Empty;
        itemId = Guid.Empty;
        using var document = JsonDocument.Parse(payload);
        JsonElement root = Unwrap(document.RootElement);
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement cart in root.EnumerateArray())
            {
                if (TryMatchItem(cart, productId, out cartId, out itemId))
                {
                    return true;
                }
            }

            return false;
        }

        return TryMatchItem(root, productId, out cartId, out itemId);
    }

    private static bool TryMatchItem(JsonElement cart, Guid productId, out Guid cartId, out Guid itemId)
    {
        cartId = Guid.Empty;
        itemId = Guid.Empty;
        if (!TryReadGuid(cart, "id", out cartId) && !TryReadGuid(cart, "Id", out cartId))
        {
            return false;
        }

        if (!cart.TryGetProperty("items", out JsonElement items) && !cart.TryGetProperty("Items", out items))
        {
            return false;
        }

        if (items.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (JsonElement item in items.EnumerateArray())
        {
            bool sameProduct =
                (TryReadGuid(item, "productId", out Guid lineProduct) || TryReadGuid(item, "ProductId", out lineProduct))
                && lineProduct == productId;
            bool sameVendorProduct =
                (TryReadGuid(item, "vendorProductId", out Guid vendorProduct)
                 || TryReadGuid(item, "VendorProductId", out vendorProduct))
                && vendorProduct == productId;
            if ((sameProduct || sameVendorProduct)
                && (TryReadGuid(item, "id", out itemId) || TryReadGuid(item, "Id", out itemId)))
            {
                return true;
            }
        }

        return false;
    }

    private static JsonElement Unwrap(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement data))
        {
            return data;
        }

        return root;
    }

    private static bool TryReadGuid(JsonElement element, string name, out Guid id)
    {
        id = Guid.Empty;
        return element.TryGetProperty(name, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
            && Guid.TryParse(value.GetString(), out id);
    }

    private async Task<Result<string>> SendAsync(
        HttpMethod method,
        string path,
        string bearer,
        string? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        string payload = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return payload;
        }

        string detail = payload.Length <= 800 ? payload : payload[..800];
        return Result.Failure<string>(Error.Problem(AssistantErrors.ToolDenied.Code, detail));
    }

    private static bool HasArrayItems(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement array)
        && array.ValueKind == JsonValueKind.Array
        && array.GetArrayLength() > 0;

    private static Guid? ReadGuid(JsonElement root, string name) =>
        TryReadGuid(root, name, out Guid id) ? id : null;
}
