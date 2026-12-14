using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Json;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Ordering;

internal static class AssistantOrderingQueries
{
    internal static async Task<Result<string>> GetCartAsync(
        IOrderingCartApi ordering,
        string bearer,
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        AssistantRequestCache? cache = AssistantRequestCache.Current;
        if (cache is not null && cache.TryGetCart(userId, customerId, storeId, out Result<string> cached))
        {
            return cached;
        }

        cache?.IncrementCartCalls();
        Result<string> listed = await ordering.ListCartsAsync(userId, storeId, bearer, cancellationToken);
        if (listed.IsFailure)
        {
            return listed;
        }

        Result<string> normalized = NormalizeCartJson(listed.Value, customerId);
        cache?.RememberCart(userId, customerId, storeId, normalized);
        return normalized;
    }

    internal static async Task<Result<string>> AddProductsAsync(
        IOrderingCartApi ordering,
        string bearer,
        Guid userId,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<(Guid ProductId, int Quantity)> lines,
        string idempotencyKey,
        CancellationToken cancellationToken,
        bool allowPartialStockFailures = false)
    {
        if (lines.Count == 0 || lines.Any(line => line.Quantity <= 0))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        Result<string> posted = await ordering.AddProductsAsync(
            userId,
            customerId,
            storeId,
            [.. lines.Select(line => new OrderingCartProductLine(line.ProductId, line.Quantity))],
            idempotencyKey,
            bearer,
            allowPartialStockFailures,
            pricingUserId: userId,
            isVisitorSession: false,
            cancellationToken);
        AssistantRequestCache.Current?.InvalidateMutableReads();
        if (posted.IsFailure)
        {
            return AssistantCartReply.FromTransportFailure(posted.Error.Description);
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

    internal static async Task<Result<string>> RemoveFromCartAsync(
        IOrderingCartApi ordering,
        string bearer,
        Guid userId,
        Guid customerId,
        Guid storeId,
        Guid productId,
        CancellationToken cancellationToken)
    {
        Result<string> listed = await ordering.ListCartsAsync(userId, storeId, bearer, cancellationToken);
        if (listed.IsFailure)
        {
            return listed;
        }

        Result<string> scoped = NormalizeCartJson(listed.Value, customerId);
        if (scoped.IsFailure)
        {
            return scoped;
        }

        if (!TryFindCartItem(scoped.Value, productId, out Guid cartId, out Guid itemId))
        {
            return JsonSerializer.Serialize(
                new
                {
                    success = false,
                    error = "not_in_cart",
                    productId,
                    message = "این محصول در سبد همین مشتری نیست."
                },
                AssistantJson.Web);
        }

        string key = Guid.NewGuid().ToString("N");
        return await ordering.RemoveCartItemAsync(userId, cartId, itemId, key, bearer, cancellationToken);
    }

    internal static Task<Result<string>> GetRecentOrdersAsync(
        IOrderingCartApi ordering,
        string bearer,
        Guid userId,
        Guid customerId,
        Guid storeId,
        int limit,
        CancellationToken cancellationToken) =>
        ordering.GetRecentOrdersAsync(userId, customerId, storeId, limit, bearer, cancellationToken);

    internal static Task<Result<string>> PreviewCheckoutAsync(
        IOrderingCartApi ordering,
        Guid cartId,
        Guid userId,
        string bearer,
        string bodyJson,
        CancellationToken cancellationToken) =>
        ordering.PreviewCheckoutAsync(userId, cartId, bearer, bodyJson, userId, false, cancellationToken);

    internal static Task<Result<string>> ConfirmCheckoutAsync(
        IOrderingCartApi ordering,
        Guid cartId,
        Guid userId,
        string bearer,
        string bodyJson,
        CancellationToken cancellationToken) =>
        ordering.ConfirmCheckoutAsync(userId, userId, cartId, bearer, bodyJson, null, userId, false, cancellationToken);

    internal static string NormalizeAddJson(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        JsonElement root = Unwrap(document.RootElement);
        bool addedAny = HasArrayItems(root, "added") || HasArrayItems(root, "Added");
        Guid? cartId = ReadGuid(root, "cartId") ?? ReadGuid(root, "CartId");
        bool skipped = HasArrayItems(root, "skipped") || HasArrayItems(root, "Skipped");
        bool replayed = ReadBool(root, "replayed") || ReadBool(root, "Replayed");
        bool changed = addedAny || replayed && cartId is not null && !skipped;
        JsonElement snapshot = JsonSerializer.Deserialize<JsonElement>(root.GetRawText());
        return JsonSerializer.Serialize(
            new
            {
                success = changed,
                cartId,
                added = addedAny,
                skipped,
                replayed,
                message = changed
                    ? "محصول به سبد همین مشتری اضافه شد."
                    : AssistantCartReply.Skipped(snapshot),
                result = snapshot
            },
            AssistantJson.Web);
    }

    internal static Result<string> NormalizeCartJson(string payload, Guid customerId) =>
        AssistantCartSnapshotReader.ToNormalizedResult(
            AssistantCartSnapshotReader.FromResult(Result.Success(payload), customerId));

    internal static AssistantCartSnapshot ReadCartSnapshot(Result<string> payload, Guid customerId) =>
        AssistantCartSnapshotReader.FromResult(payload, customerId);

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

        if ((cart.TryGetProperty("vendorBranches", out JsonElement branches)
                || cart.TryGetProperty("VendorBranches", out branches))
            && branches.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement branch in branches.EnumerateArray())
            {
                if (TryMatchInItems(branch, productId, out itemId))
                {
                    return true;
                }
            }
        }

        return TryMatchInItems(cart, productId, out itemId);
    }

    private static bool TryMatchInItems(JsonElement parent, Guid productId, out Guid itemId)
    {
        itemId = Guid.Empty;
        if (!parent.TryGetProperty("items", out JsonElement items) && !parent.TryGetProperty("Items", out items))
        {
            return false;
        }

        if (items.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (JsonElement item in items.EnumerateArray())
        {
            bool sameProduct = TryReadLineProductId(item, out Guid lineProduct) && lineProduct == productId;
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

    private static bool TryReadLineProductId(JsonElement item, out Guid productId)
    {
        if (TryReadGuid(item, "productId", out productId) || TryReadGuid(item, "ProductId", out productId))
        {
            return true;
        }

        if (item.TryGetProperty("product", out JsonElement product) || item.TryGetProperty("Product", out product))
        {
            return TryReadGuid(product, "id", out productId) || TryReadGuid(product, "Id", out productId);
        }

        productId = Guid.Empty;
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

    private static bool ReadBool(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return false;
        }

        if (value.ValueKind == JsonValueKind.True)
        {
            return true;
        }

        return value.ValueKind == JsonValueKind.String
            && bool.TryParse(value.GetString(), out bool parsed)
            && parsed;
    }

    private static bool HasArrayItems(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement array)
        && array.ValueKind == JsonValueKind.Array
        && array.GetArrayLength() > 0;

    private static Guid? ReadGuid(JsonElement root, string name) =>
        TryReadGuid(root, name, out Guid id) ? id : null;
}
