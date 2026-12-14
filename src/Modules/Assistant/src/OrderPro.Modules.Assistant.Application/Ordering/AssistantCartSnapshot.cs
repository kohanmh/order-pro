using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Json;

namespace OrderPro.Modules.Assistant.Application.Ordering;

/// <summary>
/// Shared Ordering cart payload reader. One contract, one interpreter for Assistant tools.
/// </summary>
internal enum AssistantCartStatus
{
    Valid = 0,
    ValidEmpty = 1,
    Incomplete = 2,
    Invalid = 3,
    Unavailable = 4
}

internal sealed record AssistantCartLine(
    Guid ProductId,
    Guid? ItemId,
    Guid? VendorProductId,
    Guid? VendorBranchId,
    int Quantity);

internal sealed record AssistantCartSnapshot(
    AssistantCartStatus Status,
    string? ErrorCode,
    Guid? CustomerId,
    Guid? CartId,
    IReadOnlyList<AssistantCartLine> Lines,
    string? NormalizedJson)
{
    internal bool IsTrusted => Status is AssistantCartStatus.Valid or AssistantCartStatus.ValidEmpty;

    internal HashSet<Guid> ProductIds => [.. Lines.Select(line => line.ProductId).Where(id => id != Guid.Empty)];
}

internal static class AssistantCartSnapshotReader
{
    private static readonly Error PayloadInvalid = Error.Problem(
        "Assistant.CartPayloadInvalid",
        "پاسخ سبد نامعتبر 뿯ڽا ناقص است.");

    private static readonly Error PayloadIncomplete = Error.Problem(
        "Assistant.CartPayloadIncomplete",
        "پاسخ سبد ناقص است و برا뿯ڽ پ뿯ڽشنهاد وابسته به سبد قابل اعتماد ن뿯ڽست.");

    internal static AssistantCartSnapshot FromTransportFailure(Error error) =>
        new(
            AssistantCartStatus.Unavailable,
            string.IsNullOrWhiteSpace(error.Code) ? "cart_unavailable" : error.Code,
            null,
            null,
            [],
            null);

    internal static AssistantCartSnapshot FromResult(Result<string> payload, Guid expectedCustomerId)
    {
        if (payload.IsFailure)
        {
            return FromTransportFailure(payload.Error);
        }

        if (string.IsNullOrWhiteSpace(payload.Value))
        {
            return new AssistantCartSnapshot(
                AssistantCartStatus.Invalid,
                PayloadInvalid.Code,
                expectedCustomerId,
                null,
                [],
                null);
        }

        try
        {
            using var document = JsonDocument.Parse(payload.Value);
            return ParseRoot(document.RootElement, expectedCustomerId);
        }
        catch (JsonException)
        {
            return new AssistantCartSnapshot(
                AssistantCartStatus.Invalid,
                PayloadInvalid.Code,
                expectedCustomerId,
                null,
                [],
                null);
        }
    }

    internal static Result<string> ToNormalizedResult(AssistantCartSnapshot snapshot) =>
        snapshot.Status switch
        {
            AssistantCartStatus.Valid or AssistantCartStatus.ValidEmpty
                when !string.IsNullOrWhiteSpace(snapshot.NormalizedJson) =>
                Result.Success(snapshot.NormalizedJson!),
            AssistantCartStatus.Incomplete => Result.Failure<string>(PayloadIncomplete),
            AssistantCartStatus.Unavailable when !string.IsNullOrWhiteSpace(snapshot.ErrorCode) =>
                Result.Failure<string>(Error.Problem(snapshot.ErrorCode!, "سبد در دسترس ن뿯ڽست.")),
            _ => Result.Failure<string>(PayloadInvalid)
        };

    private static AssistantCartSnapshot ParseRoot(JsonElement root, Guid expectedCustomerId)
    {
        JsonElement unwrapped = Unwrap(root);
        if (unwrapped.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement cart in unwrapped.EnumerateArray())
            {
                if (!MatchesCustomer(cart, expectedCustomerId))
                {
                    continue;
                }

                return ParseCartObject(cart, expectedCustomerId);
            }

            JsonElement? only = unwrapped.GetArrayLength() == 1 ? unwrapped[0] : null;
            if (only is JsonElement single && !HasCustomer(single))
            {
                return ParseCartObject(single, expectedCustomerId);
            }

            return ValidEmpty(expectedCustomerId);
        }

        if (unwrapped.ValueKind != JsonValueKind.Object)
        {
            return Invalid(expectedCustomerId);
        }

        if (HasCustomer(unwrapped) && !MatchesCustomer(unwrapped, expectedCustomerId))
        {
            return ValidEmpty(expectedCustomerId);
        }

        return ParseCartObject(unwrapped, expectedCustomerId);
    }

    private static AssistantCartSnapshot ParseCartObject(JsonElement cart, Guid expectedCustomerId)
    {
        if (cart.ValueKind != JsonValueKind.Object)
        {
            return Invalid(expectedCustomerId);
        }

        Guid? cartId = ReadGuid(cart, "id", "Id");
        Guid? customerId = ReadGuid(cart, "customerId", "CustomerId") ?? expectedCustomerId;

        if (TryGetProperty(cart, out JsonElement branches, "vendorBranches", "VendorBranches"))
        {
            if (branches.ValueKind != JsonValueKind.Array)
            {
                return Invalid(expectedCustomerId);
            }

            if (branches.GetArrayLength() == 0)
            {
                return new AssistantCartSnapshot(
                    AssistantCartStatus.ValidEmpty,
                    null,
                    customerId,
                    cartId,
                    [],
                    cart.GetRawText());
            }

            var lines = new List<AssistantCartLine>();
            foreach (JsonElement branch in branches.EnumerateArray())
            {
                if (branch.ValueKind != JsonValueKind.Object)
                {
                    return Incomplete(expectedCustomerId, cartId, customerId);
                }

                Guid? branchId = ReadGuid(branch, "vendorBranchId", "VendorBranchId");
                if (!TryGetProperty(branch, out JsonElement branchItems, "items", "Items")
                    || branchItems.ValueKind != JsonValueKind.Array)
                {
                    return Incomplete(expectedCustomerId, cartId, customerId);
                }

                Result<IReadOnlyList<AssistantCartLine>> parsed = ParseItems(branchItems, branchId);
                if (parsed.IsFailure)
                {
                    return parsed.Error.Code == PayloadIncomplete.Code
                        ? Incomplete(expectedCustomerId, cartId, customerId)
                        : Invalid(expectedCustomerId);
                }

                lines.AddRange(parsed.Value);
            }

            return new AssistantCartSnapshot(
                lines.Count == 0 ? AssistantCartStatus.ValidEmpty : AssistantCartStatus.Valid,
                null,
                customerId,
                cartId,
                lines,
                cart.GetRawText());
        }

        if (TryGetProperty(cart, out JsonElement items, "items", "Items"))
        {
            if (items.ValueKind != JsonValueKind.Array)
            {
                return Invalid(expectedCustomerId);
            }

            Result<IReadOnlyList<AssistantCartLine>> parsed = ParseItems(items, vendorBranchId: null);
            if (parsed.IsFailure)
            {
                return parsed.Error.Code == PayloadIncomplete.Code
                    ? Incomplete(expectedCustomerId, cartId, customerId)
                    : Invalid(expectedCustomerId);
            }

            return new AssistantCartSnapshot(
                parsed.Value.Count == 0 ? AssistantCartStatus.ValidEmpty : AssistantCartStatus.Valid,
                null,
                customerId,
                cartId,
                parsed.Value,
                cart.GetRawText());
        }

        return Invalid(expectedCustomerId);
    }

    private static Result<IReadOnlyList<AssistantCartLine>> ParseItems(
        JsonElement items,
        Guid? vendorBranchId)
    {
        var lines = new List<AssistantCartLine>();
        var seenProducts = new HashSet<Guid>();
        foreach (JsonElement item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                return Result.Failure<IReadOnlyList<AssistantCartLine>>(PayloadIncomplete);
            }

            if (!TryReadLineProductId(item, out Guid productId) || productId == Guid.Empty)
            {
                return Result.Failure<IReadOnlyList<AssistantCartLine>>(PayloadIncomplete);
            }

            int quantity = ReadQuantity(item);
            if (quantity < 0)
            {
                return Result.Failure<IReadOnlyList<AssistantCartLine>>(PayloadIncomplete);
            }

            // Duplicated products are kept as separate lines; callers may aggregate.
            _ = seenProducts.Add(productId);
            lines.Add(new AssistantCartLine(
                productId,
                ReadGuid(item, "id", "Id"),
                ReadGuid(item, "vendorProductId", "VendorProductId"),
                vendorBranchId ?? ReadGuid(item, "vendorBranchId", "VendorBranchId"),
                quantity));
        }

        return Result.Success<IReadOnlyList<AssistantCartLine>>(lines);
    }

    private static AssistantCartSnapshot ValidEmpty(Guid customerId) =>
        new(
            AssistantCartStatus.ValidEmpty,
            null,
            customerId,
            null,
            [],
            JsonSerializer.Serialize(
                new
                {
                    customerId,
                    vendorBranches = Array.Empty<object>()
                },
                AssistantJson.Web));

    private static AssistantCartSnapshot Incomplete(Guid expectedCustomerId, Guid? cartId, Guid? customerId) =>
        new(
            AssistantCartStatus.Incomplete,
            PayloadIncomplete.Code,
            customerId ?? expectedCustomerId,
            cartId,
            [],
            null);

    private static AssistantCartSnapshot Invalid(Guid expectedCustomerId) =>
        new(
            AssistantCartStatus.Invalid,
            PayloadInvalid.Code,
            expectedCustomerId,
            null,
            [],
            null);

    private static bool TryReadLineProductId(JsonElement item, out Guid productId)
    {
        if (TryReadGuidProperty(item, out productId, "productId", "ProductId"))
        {
            return true;
        }

        if (item.TryGetProperty("product", out JsonElement product)
            || item.TryGetProperty("Product", out product))
        {
            return TryReadGuidProperty(product, out productId, "id", "Id");
        }

        productId = Guid.Empty;
        return false;
    }

    private static int ReadQuantity(JsonElement item)
    {
        foreach (string name in new[] { "quantity", "Quantity", "qty", "Qty" })
        {
            if (!item.TryGetProperty(name, out JsonElement value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int qty))
            {
                return qty;
            }

            if (value.ValueKind == JsonValueKind.String
                && int.TryParse(value.GetString(), out int parsed))
            {
                return parsed;
            }
        }

        return 0;
    }

    private static JsonElement Unwrap(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement data))
        {
            return data;
        }

        return root;
    }

    private static bool TryGetProperty(JsonElement element, out JsonElement value, params string[] names)
    {
        foreach (string name in names)
        {
            if (element.TryGetProperty(name, out value))
            {
                return true;
            }
        }

        value = default;
        return false;
    }

    private static Guid? ReadGuid(JsonElement element, params string[] names) =>
        TryReadGuidProperty(element, out Guid id, names) ? id : null;

    private static bool TryReadGuidProperty(JsonElement element, out Guid id, params string[] names)
    {
        id = Guid.Empty;
        foreach (string name in names)
        {
            if (!element.TryGetProperty(name, out JsonElement value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.String
                && Guid.TryParse(value.GetString(), out id)
                && id != Guid.Empty)
            {
                return true;
            }

            if (value.ValueKind == JsonValueKind.Null
                || (value.ValueKind == JsonValueKind.String
                    && (string.IsNullOrWhiteSpace(value.GetString())
                        || Guid.TryParse(value.GetString(), out Guid empty) && empty == Guid.Empty)))
            {
                id = Guid.Empty;
                return false;
            }
        }

        return false;
    }

    private static bool MatchesCustomer(JsonElement cart, Guid customerId)
    {
        if (customerId == Guid.Empty)
        {
            return true;
        }

        return HasCustomer(cart)
            && TryReadGuidProperty(cart, out Guid id, "customerId", "CustomerId")
            && id == customerId;
    }

    private static bool HasCustomer(JsonElement cart) =>
        cart.ValueKind == JsonValueKind.Object
        && (cart.TryGetProperty("customerId", out _) || cart.TryGetProperty("CustomerId", out _));
}
