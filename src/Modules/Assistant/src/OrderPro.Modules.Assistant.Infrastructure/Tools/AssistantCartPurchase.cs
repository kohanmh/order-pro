using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Application.Abstractions.Pricing;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Json;

namespace OrderPro.Modules.Assistant.Infrastructure.Tools;

internal static class AssistantCartPurchase
{
    internal sealed record PreparedLine(
        Guid ProductId,
        string Name,
        AssistantQuantityUnit Unit,
        decimal RequestedAmount,
        int BaseQuantity,
        Guid? VendorBranchId,
        string? RejectReason);

    private sealed record CartOutcomeLine(
        Guid ProductId,
        string Name,
        string Unit,
        decimal RequestedQuantity,
        int BaseQuantity,
        int AddedQuantity,
        string? ReasonCode,
        string Status);

    internal static async Task<Result<string>> CheckAvailabilityAsync(
        IAssistantCatalogClient catalog,
        IAssistantPricingClient pricing,
        IAssistantOrderingClient ordering,
        IAssistantHttpGateway http,
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = ReadProductIds(root);
        if (productIds.Length == 0)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        if (!AssistantCartQuantity.TryParseUnit(ReadString(root, "unit"), out AssistantQuantityUnit unit))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidUnit",
                "واحد باید عدد یا کارتن باشد."));
        }

        decimal requestedAmount = ReadDecimal(root, "quantity", fallback: 1m);
        Result<IReadOnlyList<PreparedLine>> prepared = await PrepareLinesAsync(
            catalog,
            pricing,
            scope,
            productIds.Select(id => (id, requestedAmount, unit)).ToArray(),
            enforceShownList: false,
            cancellationToken);
        if (prepared.IsFailure)
        {
            return Result.Failure<string>(prepared.Error);
        }

        var items = new List<object>();
        foreach (PreparedLine line in prepared.Value)
        {
            if (line.RejectReason is not null)
            {
                items.Add(new
                {
                    productId = line.ProductId,
                    name = line.Name,
                    unit = AssistantCartQuantity.UnitLabel(line.Unit),
                    requestedQuantity = line.RequestedAmount,
                    baseQuantity = line.BaseQuantity,
                    vendorBranchId = line.VendorBranchId,
                    orderable = false,
                    inStock = false,
                    status = line.RejectReason,
                    available = 0m
                });
                continue;
            }

            Result<decimal> stock = await ReadAvailableAsync(
                http,
                scope,
                line.ProductId,
                line.VendorBranchId,
                cancellationToken);
            if (stock.IsFailure)
            {
                items.Add(new
                {
                    productId = line.ProductId,
                    name = line.Name,
                    unit = AssistantCartQuantity.UnitLabel(line.Unit),
                    requestedQuantity = line.RequestedAmount,
                    baseQuantity = line.BaseQuantity,
                    vendorBranchId = line.VendorBranchId,
                    orderable = false,
                    inStock = false,
                    status = "availability_check_failed",
                    available = 0m,
                    detail = stock.Error.Code
                });
                continue;
            }

            int existing = await ReadCartQuantityAsync(ordering, scope, line.ProductId, cancellationToken);
            int required = line.BaseQuantity + existing;
            bool enough = stock.Value >= required;
            items.Add(new
            {
                productId = line.ProductId,
                name = line.Name,
                unit = AssistantCartQuantity.UnitLabel(line.Unit),
                requestedQuantity = line.RequestedAmount,
                baseQuantity = line.BaseQuantity,
                existingCartQuantity = existing,
                requiredQuantity = required,
                vendorBranchId = line.VendorBranchId,
                available = stock.Value,
                orderable = enough,
                inStock = enough,
                status = enough ? "orderable" : "insufficient_stock"
            });
        }

        return JsonSerializer.Serialize(new { success = true, storeId = scope.StoreId, items }, AssistantJson.Web);
    }

    internal static async Task<Result<string>> AddPreparedAsync(
        IAssistantCatalogClient catalog,
        IAssistantPricingClient pricing,
        IAssistantOrderingClient ordering,
        IAssistantHttpGateway http,
        IReadOnlyList<(Guid ProductId, decimal Amount, AssistantQuantityUnit Unit)> requests,
        AssistantToolScope scope,
        string idempotencyKey,
        bool onlyAvailable,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<PreparedLine>> prepared = await PrepareLinesAsync(
            catalog,
            pricing,
            scope,
            requests.Select(item => (item.ProductId, item.Amount, item.Unit)).ToArray(),
            enforceShownList: true,
            cancellationToken);
        if (prepared.IsFailure)
        {
            return Result.Failure<string>(prepared.Error);
        }

        var liveChecked = new List<PreparedLine>();
        foreach (PreparedLine line in prepared.Value)
        {
            if (line.RejectReason is not null || !onlyAvailable)
            {
                liveChecked.Add(line);
                continue;
            }

            Result<decimal> stock = await ReadAvailableAsync(
                http,
                scope,
                line.ProductId,
                line.VendorBranchId,
                cancellationToken);
            if (stock.IsFailure)
            {
                liveChecked.Add(line with { RejectReason = "availability_check_failed" });
                continue;
            }

            int existing = await ReadCartQuantityAsync(ordering, scope, line.ProductId, cancellationToken);
            if (stock.Value < line.BaseQuantity + existing)
            {
                liveChecked.Add(line with { RejectReason = "insufficient_stock" });
                continue;
            }

            liveChecked.Add(line);
        }

        List<CartOutcomeLine> rejected =
        [
            .. liveChecked
                .Where(line => line.RejectReason is not null)
                .Select(line => new CartOutcomeLine(
                    line.ProductId,
                    line.Name,
                    AssistantCartQuantity.UnitLabel(line.Unit),
                    line.RequestedAmount,
                    line.BaseQuantity,
                    0,
                    line.RejectReason,
                    "rejected"))
        ];

        (Guid ProductId, int Quantity)[] eligible =
        [
            .. liveChecked
                .Where(line => line.RejectReason is null)
                .Select(line => (line.ProductId, line.BaseQuantity))
        ];

        if (eligible.Length == 0)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                added = Array.Empty<object>(),
                skipped = rejected,
                message = "هیچ کالای واجد شرایطی برای افزودن به سبد نماند."
            }, AssistantJson.Web);
        }

        Result<string> posted = await ordering.AddProductsAsync(
            scope.Bearer,
            scope.CustomerId,
            scope.StoreId,
            eligible,
            idempotencyKey,
            cancellationToken,
            allowPartialStockFailures: onlyAvailable);
        if (posted.IsFailure)
        {
            return posted;
        }

        return MergeAddResult(posted.Value, liveChecked, rejected);
    }

    private static string MergeAddResult(
        string orderingJson,
        IReadOnlyList<PreparedLine> prepared,
        List<CartOutcomeLine> preRejected)
    {
        var byId = prepared.ToDictionary(line => line.ProductId);
        var added = new List<CartOutcomeLine>();
        var skipped = new List<CartOutcomeLine>(preRejected);
        try
        {
            using var document = JsonDocument.Parse(orderingJson);
            JsonElement root = document.RootElement;
            if (root.TryGetProperty("result", out JsonElement nested) && nested.ValueKind == JsonValueKind.Object)
            {
                root = nested;
            }

            bool success = root.TryGetProperty("success", out JsonElement successNode)
                && successNode.ValueKind == JsonValueKind.True;
            AppendLines(root, "added", added, byId, confirmed: true);
            AppendLines(root, "skipped", skipped, byId, confirmed: false);

            if (!success
                && added.Count == 0
                && !root.TryGetProperty("skipped", out _)
                && preRejected.Count == 0)
            {
                return JsonSerializer.Serialize(new
                {
                    success = false,
                    added,
                    skipped,
                    status = "unverified",
                    message = root.TryGetProperty("message", out JsonElement message)
                        && message.ValueKind == JsonValueKind.String
                        ? message.GetString()
                        : "نتیجه ثبت سبد قطعی نیست؛ کالای خاصی به\u200Cعنوان علت رد نشده است.",
                    result = JsonSerializer.Deserialize<JsonElement>(orderingJson)
                }, AssistantJson.Web);
            }

            return JsonSerializer.Serialize(new
            {
                success = added.Count > 0,
                added,
                skipped,
                result = JsonSerializer.Deserialize<JsonElement>(orderingJson)
            }, AssistantJson.Web);
        }
        catch (JsonException)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                status = "unverified",
                added = Array.Empty<CartOutcomeLine>(),
                skipped = preRejected,
                message = "نتیجه ثبت سبد قابل تأیید نیست.",
                raw = orderingJson
            }, AssistantJson.Web);
        }
    }

    private static void AppendLines(
        JsonElement root,
        string property,
        List<CartOutcomeLine> target,
        Dictionary<Guid, PreparedLine> byId,
        bool confirmed)
    {
        if (!root.TryGetProperty(property, out JsonElement array) || array.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (JsonElement item in array.EnumerateArray())
        {
            if (!TryReadGuid(item, out Guid productId, "productId", "ProductId"))
            {
                continue;
            }

            byId.TryGetValue(productId, out PreparedLine? prepared);
            int quantity = ReadInt(item, "quantity")
                ?? ReadInt(item, "Quantity")
                ?? prepared?.BaseQuantity
                ?? 0;
            string? reason = ReadString(item, "reasonCode")
                ?? ReadString(item, "reason")
                ?? ReadString(item, "ReasonCode");
            target.Add(new CartOutcomeLine(
                productId,
                prepared?.Name ?? productId.ToString("D"),
                prepared is null
                    ? "عدد"
                    : AssistantCartQuantity.UnitLabel(prepared.Unit),
                prepared?.RequestedAmount ?? quantity,
                prepared?.BaseQuantity ?? quantity,
                confirmed ? quantity : 0,
                reason,
                confirmed ? "added" : "skipped"));
        }
    }

    private static async Task<Result<IReadOnlyList<PreparedLine>>> PrepareLinesAsync(
        IAssistantCatalogClient catalog,
        IAssistantPricingClient pricing,
        AssistantToolScope scope,
        IReadOnlyList<(Guid ProductId, decimal Amount, AssistantQuantityUnit Unit)> requests,
        bool enforceShownList,
        CancellationToken cancellationToken)
    {
        if (requests.Count == 0)
        {
            return Result.Failure<IReadOnlyList<PreparedLine>>(AssistantErrors.Invalid);
        }

        HashSet<Guid>? shown = scope.ShownProductIds is { Count: > 0 }
            ? [.. scope.ShownProductIds]
            : null;

        Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>> packaging = await catalog.GetPackagingAsync(
            scope.Bearer,
            scope.CustomerId,
            scope.StoreId,
            [.. requests.Select(item => item.ProductId)],
            cancellationToken);
        if (packaging.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PreparedLine>>(packaging.Error);
        }

        var converted = new List<(Guid ProductId, string Name, AssistantQuantityUnit Unit, decimal Amount, int BaseQuantity, string? Reject)>();
        foreach ((Guid ProductId, decimal Amount, AssistantQuantityUnit Unit) request in requests)
        {
            packaging.Value.TryGetValue(request.ProductId, out AssistantProductPackaging? pack);
            string name = pack?.Name ?? request.ProductId.ToString("D");
            if (enforceShownList && shown is not null && !shown.Contains(request.ProductId))
            {
                converted.Add((request.ProductId, name, request.Unit, request.Amount, 0, "not_in_shown_list"));
                continue;
            }

            if (pack is null)
            {
                converted.Add((request.ProductId, name, request.Unit, request.Amount, 0, "product_not_found"));
                continue;
            }

            Result<int> baseQuantity = AssistantCartQuantity.ToBaseQuantity(
                request.Amount,
                request.Unit,
                pack.PiecesPerCarton);
            if (baseQuantity.IsFailure)
            {
                converted.Add((request.ProductId, name, request.Unit, request.Amount, 0, baseQuantity.Error.Code));
                continue;
            }

            Result packOk = AssistantCartQuantity.EnsurePackCompatible(baseQuantity.Value, pack.PackSize);
            if (packOk.IsFailure)
            {
                converted.Add((request.ProductId, name, request.Unit, request.Amount, baseQuantity.Value, packOk.Error.Code));
                continue;
            }

            converted.Add((request.ProductId, name, request.Unit, request.Amount, baseQuantity.Value, null));
        }

        (Guid ProductId, int Quantity)[] offerLines =
        [
            .. converted.Where(item => item.Reject is null).Select(item => (item.ProductId, item.BaseQuantity))
        ];
        IReadOnlyList<AssistantResolvedOffer> offers = offerLines.Length == 0
            ? []
            : await pricing.ResolveOffersAsync(
                scope.Bearer,
                scope.CustomerId,
                scope.StoreId,
                offerLines,
                cancellationToken);
        var offerById = offers.ToDictionary(item => item.ProductId);

        var result = new List<PreparedLine>();
        foreach ((Guid ProductId, string Name, AssistantQuantityUnit Unit, decimal Amount, int BaseQuantity, string? Reject) item in converted)
        {
            if (item.Reject is not null)
            {
                result.Add(new PreparedLine(item.ProductId, item.Name, item.Unit, item.Amount, item.BaseQuantity, null, item.Reject));
                continue;
            }

            if (!offerById.TryGetValue(item.ProductId, out AssistantResolvedOffer? offer)
                || !string.IsNullOrWhiteSpace(offer.SkipReason)
                || offer.VendorBranchId is null)
            {
                result.Add(new PreparedLine(
                    item.ProductId,
                    item.Name,
                    item.Unit,
                    item.Amount,
                    item.BaseQuantity,
                    offer?.VendorBranchId,
                    offer?.SkipReason ?? "offer_unavailable"));
                continue;
            }

            result.Add(new PreparedLine(
                item.ProductId,
                item.Name,
                item.Unit,
                item.Amount,
                item.BaseQuantity,
                offer.VendorBranchId,
                null));
        }

        return result;
    }

    private static async Task<Result<decimal>> ReadAvailableAsync(
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        Guid productId,
        Guid? vendorBranchId,
        CancellationToken cancellationToken)
    {
        string path =
            $"v1/inventory/assistant/customer/products/{productId:D}/availability?storeId={scope.StoreId:D}";
        if (vendorBranchId is Guid branch && branch != Guid.Empty)
        {
            path += $"&vendorBranchId={branch:D}";
        }

        Result<string> payload = await http.SendAsync(
            "Assistant.Inventory",
            "GET",
            path,
            scope.Bearer,
            null,
            cancellationToken);
        if (payload.IsFailure)
        {
            return Result.Failure<decimal>(payload.Error);
        }

        try
        {
            using var document = JsonDocument.Parse(payload.Value);
            if (document.RootElement.TryGetProperty("available", out JsonElement available)
                && available.TryGetDecimal(out decimal amount))
            {
                return amount;
            }

            return 0m;
        }
        catch (JsonException)
        {
            return Result.Failure<decimal>(AssistantErrors.Invalid);
        }
    }

    private static async Task<int> ReadCartQuantityAsync(
        IAssistantOrderingClient ordering,
        AssistantToolScope scope,
        Guid productId,
        CancellationToken cancellationToken)
    {
        Result<string> cart = await ordering.GetCartAsync(
            scope.Bearer,
            scope.CustomerId,
            scope.StoreId,
            cancellationToken);
        if (cart.IsFailure)
        {
            return 0;
        }

        try
        {
            using var document = JsonDocument.Parse(cart.Value);
            if (!document.RootElement.TryGetProperty("items", out JsonElement items)
                || items.ValueKind != JsonValueKind.Array)
            {
                return 0;
            }

            int total = 0;
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (TryReadGuid(item, out Guid id, "productId", "ProductId") && id == productId
                    || TryReadGuid(item, out Guid vendorProduct, "vendorProductId", "VendorProductId")
                        && vendorProduct == productId)
                {
                    total += ReadInt(item, "quantity") ?? ReadInt(item, "Quantity") ?? 0;
                }
            }

            return total;
        }
        catch (JsonException)
        {
            return 0;
        }
    }

    internal static Guid[] ReadProductIds(JsonElement root)
    {
        var ids = new List<Guid>();
        if ((root.TryGetProperty("product_ids", out JsonElement array) || root.TryGetProperty("productIds", out array))
            && array.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in array.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && Guid.TryParse(item.GetString(), out Guid id))
                {
                    ids.Add(id);
                }
            }
        }

        if (TryReadGuid(root, out Guid single, "product_id", "productId"))
        {
            ids.Add(single);
        }

        return [.. ids.Distinct().Take(24)];
    }

    internal static bool TryReadGuid(JsonElement root, out Guid id, params string[] names)
    {
        foreach (string name in names)
        {
            if (!root.TryGetProperty(name, out JsonElement value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out id))
            {
                return true;
            }
        }

        id = Guid.Empty;
        return false;
    }

    internal static string ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    internal static decimal ReadDecimal(JsonElement root, string name, decimal fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return fallback;
        }

        return value.TryGetDecimal(out decimal number) ? number : fallback;
    }

    internal static int? ReadInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        if (value.TryGetInt32(out int number))
        {
            return number;
        }

        return int.TryParse(value.ToString(), out int parsed) ? parsed : null;
    }

    internal static bool ReadBool(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;
}
