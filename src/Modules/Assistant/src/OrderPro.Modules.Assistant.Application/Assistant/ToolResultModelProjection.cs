using System.Text.Json;
using System.Text.Json.Nodes;

namespace OrderPro.Modules.Assistant.Application.Assistant;

internal static class ToolResultModelProjection
{
    private const int MaxItems = 24;
    private const int MaxStringLength = 256;
    private const int MaxOutputLength = 12000;

    private static readonly HashSet<string> StockQuantityFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "available", "availableQuantity", "onHand", "onHandQuantity", "reserved", "quarantined",
        "warehouseCount", "stock", "stockQuantity", "inventory", "inventoryQuantity", "branchAvailable",
        // Boolean/stock-adjacent fields that can leak branch inventory magnitudes to the model.
        "inStock", "remainingQuantity", "raw"
    };

    private static readonly HashSet<string> RootFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "success", "status", "statusCode", "error", "code", "detail", "message", "reason",
        "cartId", "orderId", "orderNumber", "vendorId", "vendorBranchId", "productId", "vendorProductId",
        "name", "title", "currency", "unit", "quantity", "requestedQuantity", "confirmedQuantity",
        "subtotal", "subtotalMinorUnits", "total", "totalMinorUnits", "payableMinorUnits", "discountMinorUnits",
        "taxMinorUnits", "price", "basePrice", "discountPrice", "finalPrice", "amount", "amountMinorUnits",
        "discountPercent", "minimumQuantity", "orderable", "orderabilityStatus",
        "baseQuantity", "requiredQuantity", "existingCartQuantity", "addedQuantity",
        "replayed", "duplicated", "applied", "eligible", "conditionsMet", "purchaseConditionMet",
        "requiresCode", "nextAction", "generatedCount", "detectedCount", "skippedExistingCount", "totalCount",
        "page", "pageSize", "hasNextPage", "hasPreviousPage", "hasMore", "truncated", "eta", "estimatedAtUtc",
        "validUntilUtc", "startsAtUtc", "endsAtUtc", "rowVersion", "group", "groupKey", "suggestionReason", "summary", "cart",
        "substituteKind", "intent", "requiresConfirmation", "matchState", "requestedAmount", "requestedUnit",
        "finalUnitPrice", "amountBeforeDiscount", "discountAmount", "taxAmount", "finalAmount",
        "discountConfirmed", "discountPotential", "pricedQuantity", "diagnostics", "engagementCalls",
        "requiresVendorBranch", "availability", "selectedOptionId", "tierId", "tierMinimum", "basis", "optionId",
        "catalogFactCalls", "audienceCalls", "pricingCalls", "availabilityBatchPosts", "cartStatus"
    };

    private static readonly HashSet<string> CollectionFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "items", "products", "results", "lines", "added", "skipped", "offers", "hints", "opportunities",
        "orders", "substitutes", "alternatives", "visits", "missions", "categories", "discounts", "appliedDiscounts",
        "conditions", "tiers", "cartItems", "vendorBranches", "productIds", "orderIds", "opportunityIds", "groups",
        "volumeGifts", "options"
    };

    private static readonly HashSet<string> ItemFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "id", "productId", "vendorProductId", "vendorId", "vendorBranchId", "name", "title", "sku", "barcode",
        "status", "statusCode", "reason", "reasonCode", "error", "quantity", "requestedQuantity", "confirmedQuantity",
        "unit", "currency", "price", "basePrice", "discountPrice", "finalPrice", "amount", "amountMinorUnits",
        "subtotalMinorUnits", "discountMinorUnits", "taxMinorUnits", "totalMinorUnits", "payableMinorUnits",
        "discountPercent", "orderable", "orderabilityStatus", "eligible", "conditionsMet", "applied",
        "baseQuantity", "requiredQuantity", "existingCartQuantity", "addedQuantity",
        "replayed", "duplicated", "nextAction", "eta", "estimatedAtUtc", "validUntilUtc", "startsAtUtc", "endsAtUtc",
        "orderNumber", "orderId", "vendorName", "vendorBranchName", "progress", "summary",
        "expectedAtUtc",
        "group", "groupKey", "suggestionReason", "substituteKind", "brand",
        "requiresConfirmation", "matchState", "requestedAmount", "requestedUnit",
        "finalUnitPrice", "amountBeforeDiscount", "discountAmount", "taxAmount", "finalAmount",
        "discountConfirmed", "discountPotential", "pricedQuantity",
        "engagementCalls", "catalogFactCalls", "audienceCalls", "pricingCalls",
        "availabilityBatchPosts", "availabilityPosts", "cartStatus", "relatedStoreSampleSufficient",
        "itemCount", "items", "availability", "selectedOptionId", "tierId", "tierMinimum",
        "basis", "optionId", "discountId", "options"
    };

    internal static string Compact(
        string toolName,
        string? argumentsJson,
        string? resultJson)
    {
        if (!TryParse(resultJson, out JsonObject? source) || source is null)
        {
            return JsonSerializer.Serialize(new
            {
                tool = toolName,
                status = "unverified",
                reason = "invalid_result"
            });
        }

        var target = new JsonObject
        {
            ["tool"] = toolName
        };
        foreach (KeyValuePair<string, JsonNode?> property in source)
        {
            if (StockQuantityFields.Contains(property.Key))
            {
                continue;
            }

            if (RootFields.Contains(property.Key))
            {
                JsonNode? value = Normalize(property.Value);
                if (value is not null)
                {
                    target[property.Key] = value;
                }
            }
            else if (CollectionFields.Contains(property.Key) && property.Value is JsonArray array)
            {
                target[property.Key] = ProjectArray(array);
            }
        }

        if (toolName is "add_to_cart" or "remove_from_cart" or "reorder_to_cart"
            or "fill_cart_from_history" or "fill_shelf_from_filters" or "apply_visit_draft_to_cart")
        {
            AddRequested(target, argumentsJson);
        }

        if (!target.ContainsKey("success") && !target.ContainsKey("status") && !target.ContainsKey("error"))
        {
            target["status"] = "unverified";
        }

        bool truncated = RequiresTruncation(source) || (resultJson?.Length ?? 0) > MaxOutputLength;
        if (truncated)
        {
            target["truncated"] = true;
        }
        string json = target.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (json.Length <= MaxOutputLength)
        {
            return json;
        }

        bool success = target["success"]?.GetValue<bool>() == true;
        return JsonSerializer.Serialize(new
        {
            tool = toolName,
            status = success ? "success" : "unverified",
            truncated = true,
            detail = "result exceeded model context projection limit"
        });
    }

    private static void AddRequested(JsonObject target, string? argumentsJson)
    {
        if (!TryParse(argumentsJson, out JsonObject? arguments) || arguments is null)
        {
            return;
        }

        var requested = new JsonObject();
        foreach (string key in new[] { "product_id", "productId", "quantity", "order_number", "orderNumber", "visit_id", "visitId" })
        {
            if (arguments[key] is JsonNode value)
            {
                requested[key] = Normalize(value);
            }
        }

        if (requested.Count > 0)
        {
            target["requested"] = requested;
        }
    }

    private static JsonArray ProjectArray(JsonArray source)
    {
        var result = new JsonArray();
        foreach (JsonNode? item in source.Take(MaxItems))
        {
            if (item is JsonObject objectItem)
            {
                var projected = new JsonObject();
                foreach (KeyValuePair<string, JsonNode?> property in objectItem)
                {
                    if (StockQuantityFields.Contains(property.Key))
                    {
                        continue;
                    }

                    if (ItemFields.Contains(property.Key))
                    {
                        JsonNode? value = Normalize(property.Value);
                        if (value is not null)
                        {
                            projected[property.Key] = value;
                        }
                    }
                }

                EnsureOrderabilityStatus(projected);
                result.Add(projected);
            }
            else if (item is JsonValue value)
            {
                result.Add(Normalize(value));
            }
        }

        return result;
    }

    private static void EnsureOrderabilityStatus(JsonObject projected)
    {
        if (projected.ContainsKey("orderabilityStatus"))
        {
            return;
        }

        if (projected["orderable"] is JsonValue orderable
            && orderable.TryGetValue(out bool? flag)
            && flag is bool known)
        {
            projected["orderabilityStatus"] = AssistantOrderability.FromDecision(known);
        }
    }

    private static JsonNode? Normalize(JsonNode? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is JsonObject objectValue)
        {
            var result = new JsonObject();
            foreach (KeyValuePair<string, JsonNode?> property in objectValue)
            {
                if (StockQuantityFields.Contains(property.Key))
                {
                    continue;
                }

                if (ItemFields.Contains(property.Key))
                {
                    JsonNode? child = Normalize(property.Value);
                    if (child is not null)
                    {
                        result[property.Key] = child;
                    }
                }
            }

            EnsureOrderabilityStatus(result);
            return result;
        }

        if (value is JsonArray arrayValue)
        {
            return ProjectArray(arrayValue);
        }

        if (value is JsonValue jsonValue && jsonValue.TryGetValue(out string? text))
        {
            return JsonValue.Create(text is null || text.Length <= MaxStringLength
                ? text
                : text[..MaxStringLength]);
        }

        return value.DeepClone();
    }

    private static bool RequiresTruncation(JsonNode? value)
    {
        if (value is JsonArray array)
        {
            return array.Count > MaxItems || array.Any(RequiresTruncation);
        }

        if (value is JsonObject objectValue)
        {
            return objectValue.Any(property => RequiresTruncation(property.Value));
        }

        return value is JsonValue jsonValue
            && jsonValue.TryGetValue(out string? text)
            && text is not null
            && text.Length > MaxStringLength;
    }

    private static bool TryParse(string? json, out JsonObject? value)
    {
        try
        {
            value = JsonNode.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json) as JsonObject;
            return value is not null;
        }
        catch (JsonException)
        {
            value = null;
            return false;
        }
    }
}
