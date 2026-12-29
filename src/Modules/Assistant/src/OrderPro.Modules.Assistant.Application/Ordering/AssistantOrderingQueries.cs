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
        var cartWatch = System.Diagnostics.Stopwatch.StartNew();
        Result<string> listed = await ordering.ListCartsAsync(userId, storeId, bearer, cancellationToken);
        cartWatch.Stop();
        cache?.NoteStage("assistant.cart.read", cartWatch.ElapsedMilliseconds);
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

        var writeWatch = System.Diagnostics.Stopwatch.StartNew();
        Result<string> posted = await ordering.AddProductsAsync(
            userId,
            customerId,
            storeId,
            [.. lines.Select(line => new OrderingCartProductLine(line.ProductId, line.Quantity))],
            idempotencyKey,
            bearer,
            allowPartialStockFailures,
            pricingUserId: AssistantRequestCache.Current?.PricingUserId is Guid pricingUser && pricingUser != Guid.Empty
                ? pricingUser
                : userId,
            isVisitorSession: AssistantRequestCache.Current?.IsVisitorSession ?? false,
            cancellationToken);
        writeWatch.Stop();
        AssistantRequestCache.Current?.NoteStage("assistant.cart.write", writeWatch.ElapsedMilliseconds);
        AssistantRequestCache.Current?.InvalidateMutableReads();
        if (posted.IsFailure)
        {
            Result<string> failed = AssistantCartReply.FromTransportFailure(posted.Error.Description);
            using var failure = JsonDocument.Parse(failed.Value);
            string message = failure.RootElement.GetProperty("message").GetString() ?? string.Empty;
            return Result.Success(JsonSerializer.Serialize(
                new
                {
                    success = false,
                    outcome = "unknown",
                    idempotencyKey,
                    message = message + " وضعیت همین درخواست نامشخص است. سبد را دوباره بخوانید و با کلید جدید ننویسید."
                },
                AssistantJson.Web));
        }

        try
        {
            return Result.Success(NormalizeAddJson(posted.Value));
        }
        catch (JsonException)
        {
            return Result.Success(JsonSerializer.Serialize(
                new
                {
                    success = false,
                    outcome = "unknown",
                    message = "پاسخ ثبت سبد خوانده نشد. وضعیت این درخواست نامشخص است و دوباره با کلید جدید نوشته نمی\u200Cشود."
                },
                AssistantJson.Web));
        }
    }

    internal static async Task<Result<string>> RemoveFromCartAsync(
        IOrderingCartApi ordering,
        string bearer,
        Guid userId,
        Guid customerId,
        Guid storeId,
        Guid productId,
        CancellationToken cancellationToken,
        string? idempotencyKey = null)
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

        string key = string.IsNullOrWhiteSpace(idempotencyKey)
            ? $"{customerId:N}-{storeId:N}-{productId:N}"
            : idempotencyKey;
        Result<string> removed = await ordering.RemoveCartItemAsync(userId, cartId, itemId, key, bearer, cancellationToken);
        AssistantRequestCache.Current?.InvalidateMutableReads();
        return removed;
    }

    internal static Task<Result<string>> GetRecentOrdersAsync(
        IOrderingCartApi ordering,
        string bearer,
        Guid userId,
        Guid customerId,
        Guid storeId,
        int limit,
        CancellationToken cancellationToken,
        string? search = null) =>
        ordering.GetRecentOrdersAsync(userId, customerId, storeId, limit, bearer, search, cancellationToken);

    internal static async Task<Result<string>> PreviewCheckoutAsync(
        IOrderingCartApi ordering,
        Guid cartId,
        Guid userId,
        string bearer,
        string bodyJson,
        CancellationToken cancellationToken)
    {
        var previewWatch = System.Diagnostics.Stopwatch.StartNew();
        Result<string> preview = await ordering.PreviewCheckoutAsync(
            userId,
            cartId,
            bearer,
            bodyJson,
            AssistantRequestCache.Current?.PricingUserId is Guid pricingUser && pricingUser != Guid.Empty ? pricingUser : userId,
            AssistantRequestCache.Current?.IsVisitorSession ?? false,
            cancellationToken);
        previewWatch.Stop();
        AssistantRequestCache.Current?.NoteStage("assistant.checkout.preview", previewWatch.ElapsedMilliseconds);
        return preview;
    }

    internal static async Task<Result<string>> ConfirmCheckoutAsync(
        IOrderingCartApi ordering,
        Guid cartId,
        Guid userId,
        string bearer,
        string bodyJson,
        CancellationToken cancellationToken)
    {
        var confirmWatch = System.Diagnostics.Stopwatch.StartNew();
        Result<string> confirmed = await ordering.ConfirmCheckoutAsync(
            userId,
            userId,
            cartId,
            bearer,
            bodyJson,
            null,
            AssistantRequestCache.Current?.PricingUserId is Guid pricingUser && pricingUser != Guid.Empty ? pricingUser : userId,
            AssistantRequestCache.Current?.IsVisitorSession ?? false,
            cancellationToken);
        confirmWatch.Stop();
        AssistantRequestCache.Current?.NoteStage("assistant.checkout.confirm", confirmWatch.ElapsedMilliseconds);
        return confirmed;
    }

    internal static string NormalizeAddJson(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        JsonElement root = Unwrap(document.RootElement);
        Guid? cartId = ReadGuid(root, "cartId") ?? ReadGuid(root, "CartId");
        string? rowVersion = ReadString(root, "cartRowVersion") ?? ReadString(root, "rowVersion");
        bool skipped = HasArrayItems(root, "skipped") || HasArrayItems(root, "Skipped");
        bool replayed = ReadBool(root, "replayed") || ReadBool(root, "Replayed");
        bool changed = AssistantCartMutation.HasChangeEvidence(root);
        string outcome = AssistantCartMutation.Outcome(root);
        JsonElement snapshot = JsonSerializer.Deserialize<JsonElement>(root.GetRawText());
        return JsonSerializer.Serialize(
            new
            {
                success = changed,
                outcome,
                cartId,
                cartRowVersion = rowVersion,
                added = changed,
                skipped,
                replayed,
                message = AddMessage(changed, replayed, snapshot),
                lines = ReadMutationLines(root),
                result = snapshot
            },
            AssistantJson.Web);
    }

    private static object[] ReadMutationLines(JsonElement root)
    {
        var lines = new List<object>();
        AppendLines(root, "added", "Added", added: true, lines);
        AppendLines(root, "skipped", "Skipped", added: false, lines);
        return [.. lines];
    }

    private static void AppendLines(JsonElement root, string camel, string pascal, bool added, List<object> lines)
    {
        if (!root.TryGetProperty(camel, out JsonElement array) && !root.TryGetProperty(pascal, out array))
        {
            return;
        }

        if (array.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (JsonElement line in array.EnumerateArray())
        {
            if (line.ValueKind != JsonValueKind.Object || !TryReadLineProductId(line, out Guid productId))
            {
                continue;
            }

            int quantity = 0;
            if (line.TryGetProperty("quantity", out JsonElement quantityNode) && quantityNode.TryGetInt32(out int parsed))
            {
                quantity = parsed;
            }

            string? reason = ReadString(line, "reason") ?? ReadString(line, "Reason");
            lines.Add(new
            {
                productId,
                requestedQuantity = quantity,
                addedQuantity = added ? quantity : 0,
                reason
            });
        }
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

    private static string AddMessage(bool changed, bool replayed, JsonElement snapshot)
    {
        if (!changed)
        {
            return AssistantCartReply.Skipped(snapshot);
        }

        return replayed
            ? "همین درخواست قبلاً در سبد ثبت شده بود."
            : "محصول به سبد همین مشتری اضافه شد.";
    }

    private static Guid? ReadGuid(JsonElement root, string name) =>
        TryReadGuid(root, name, out Guid id) ? id : null;

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
