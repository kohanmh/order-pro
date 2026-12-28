using System.Text.Json;
using System.Text.Json.Nodes;

namespace OrderPro.Modules.Assistant.Application.Assistant;

internal static class ToolResultModelProjection
{
    private const int MaxItems = 24;
    private const int MaxStringLength = 256;
    private const int MaxOutputLength = 12000;
    private const int MaxNestedDepth = 3;

    private static readonly HashSet<string> StockQuantityFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "available", "availableQuantity", "onHand", "onHandQuantity", "reserved", "quarantined",
        "warehouseCount", "stock", "stockQuantity", "inventory", "inventoryQuantity", "branchAvailable",
        "inStock", "remainingQuantity", "raw", "warehouseId", "lotNumber", "receiptNumber"
    };

    private static readonly HashSet<string> SecretFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "token", "accessToken", "refreshToken", "bearer", "password", "secret", "sensitiveApprovalToken",
        "customerId", "userId", "phone", "mobile", "nationalId"
    };

    private static readonly HashSet<string> NoBodyTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "reject_personalized_offer", "apply_personalized_offer", "complete_scheduled_visit"
    };

    private static readonly HashSet<string> ArrayTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "get_typical_basket", "get_cart_discount_hints", "get_sales_policy_summary"
    };

    internal static string Compact(string toolName, string? argumentsJson, string? resultJson)
    {
        if ((string.IsNullOrWhiteSpace(resultJson) || resultJson.Trim() == "{}") && NoBodyTools.Contains(toolName))
        {
            return NoBody(toolName, argumentsJson);
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(string.IsNullOrWhiteSpace(resultJson) ? "null" : resultJson);
        }
        catch (JsonException)
        {
            return Unverified(toolName, "invalid_result");
        }

        if (parsed is JsonArray array)
        {
            if (!ArrayTools.Contains(toolName) && toolName is not "get_recent_orders")
            {
                return Unverified(toolName, "invalid_result");
            }

            parsed = new JsonObject { ["items"] = array.DeepClone() };
        }

        if (parsed is not JsonObject source)
        {
            return Unverified(toolName, "invalid_result");
        }

        JsonObject target = Project(toolName, source, argumentsJson, depth: 0);
        target["tool"] = toolName;
        Fit(target);
        string json = target.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (json.Length <= MaxOutputLength)
        {
            return json;
        }

        ShrinkText(target, 80);
        json = target.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (json.Length <= MaxOutputLength)
        {
            target["truncated"] = true;
            return target.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }

        KeepEssential(target);
        target["truncated"] = true;
        target["hasMore"] = true;
        return target.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    private static JsonObject Project(string toolName, JsonObject source, string? argumentsJson, int depth)
    {
        var target = new JsonObject();
        CopyStatus(source, target);
        MapIdentity(toolName, source, target);

        foreach (KeyValuePair<string, JsonNode?> property in source)
        {
            if (Drop(property.Key) || target.ContainsKey(property.Key))
            {
                continue;
            }

            if (property.Value is JsonArray array && IsCollection(toolName, property.Key))
            {
                target[property.Key] = ProjectArray(toolName, property.Key, array, depth);
                continue;
            }

            if (property.Value is JsonObject nested && IsNested(toolName, property.Key))
            {
                target[property.Key] = ProjectNested(toolName, property.Key, nested, depth);
                continue;
            }

            if (property.Value is JsonValue textValue
                && textValue.TryGetValue(out string? text)
                && IsNestedJsonField(property.Key)
                && depth < MaxNestedDepth
                && TryParseNode(text, out JsonNode? nestedJson)
                && nestedJson is not null)
            {
                target[property.Key] = ProjectNestedJson(toolName, nestedJson, depth + 1);
                continue;
            }

            if (Keep(toolName, property.Key))
            {
                JsonNode? value = CopyValue(property.Value);
                if (value is not null)
                {
                    target[property.Key] = value;
                }
            }
        }

        if (toolName is "add_to_cart" or "remove_from_cart" or "reorder_to_cart"
            or "fill_cart_from_history" or "fill_shelf_from_filters" or "apply_visit_draft_to_cart"
            or "apply_personalized_offer")
        {
            AddRequested(target, argumentsJson);
        }

        if (source["items"] is JsonArray items)
        {
            target["totalCount"] = items.Count;
            target["returnedCount"] = Math.Min(items.Count, MaxItems);
            if (items.Count == 0)
            {
                target["status"] = "empty";
            }
            else if (items.Count > MaxItems || HasLongText(source))
            {
                target["truncated"] = true;
            }
        }
        else if (HasLongText(source))
        {
            target["truncated"] = true;
        }

        if (!target.ContainsKey("success") && !target.ContainsKey("status") && !target.ContainsKey("error"))
        {
            target["status"] = HasBusinessPayload(target) ? "ok" : "unverified";
        }

        return target;
    }

    private static void CopyStatus(JsonObject source, JsonObject target)
    {
        foreach (string key in new[] { "success", "status", "outcome", "error", "code", "reason", "message", "nextAction", "replayed", "truncated" })
        {
            if (source[key] is JsonNode value)
            {
                target[key] = CopyValue(value);
            }
        }
    }

    private static void MapIdentity(string toolName, JsonObject source, JsonObject target)
    {
        if (toolName == "get_cart")
        {
            CopyGuid(source, target, "cartId", "cartId", "id");
            CopyText(source, target, "cartRowVersion", "cartRowVersion", "rowVersion");
            return;
        }

        if (toolName is "get_recent_orders" or "get_order_items" or "get_order_status" or "reorder_to_cart")
        {
            CopyGuid(source, target, "orderId", "orderId", "id");
            CopyText(source, target, "orderNumber", "orderNumber");
        }
    }

    private static JsonArray ProjectArray(string toolName, string collection, JsonArray source, int depth)
    {
        var result = new JsonArray();
        foreach (JsonNode? item in source.Take(MaxItems))
        {
            if (item is JsonObject objectItem)
            {
                result.Add(ProjectItem(toolName, collection, objectItem, depth));
            }
            else if (item is JsonValue value)
            {
                result.Add(CopyValue(value));
            }
        }

        return result;
    }

    private static JsonObject ProjectItem(string toolName, string collection, JsonObject item, int depth)
    {
        var projected = new JsonObject();
        if (toolName is "get_recent_orders" or "get_order_items" or "get_order_status")
        {
            CopyGuid(item, projected, "orderId", "orderId", "id");
        }
        else if (toolName is "list_personalized_offers" or "generate_personalized_offers")
        {
            CopyGuid(item, projected, "offerId", "offerId", "id");
        }
        else if (toolName is "get_visit_plan" or "get_scheduled_visit" or "complete_scheduled_visit")
        {
            CopyGuid(item, projected, "visitId", "visitId", "id");
        }
        else if (collection is "items" or "visits" or "orders")
        {
            CopyGuid(item, projected, "productId", "productId");
        }

        foreach (KeyValuePair<string, JsonNode?> property in item)
        {
            if (Drop(property.Key) || projected.ContainsKey(property.Key))
            {
                continue;
            }

            if (property.Key.Equals("id", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (property.Value is JsonObject nested && property.Key.Equals("product", StringComparison.OrdinalIgnoreCase))
            {
                CopyGuid(nested, projected, "productId", "id", "productId");
                CopyText(nested, projected, "name", "name");
                continue;
            }

            if (property.Value is JsonArray array && IsCollection(toolName, property.Key) && depth < MaxNestedDepth)
            {
                projected[property.Key] = ProjectArray(toolName, property.Key, array, depth + 1);
                continue;
            }

            if (property.Value is JsonObject child && IsNested(toolName, property.Key) && depth < MaxNestedDepth)
            {
                projected[property.Key] = ProjectItem(toolName, property.Key, child, depth + 1);
                continue;
            }

            if (property.Key.Equals("draftLinesJson", StringComparison.OrdinalIgnoreCase)
                && property.Value is JsonValue draftText
                && draftText.TryGetValue(out string? draftJson)
                && TryParseNode(draftJson, out JsonNode? draft)
                && draft is JsonArray draftLines)
            {
                projected["draftLines"] = ProjectArray(toolName, "draftLines", draftLines, depth + 1);
                projected["draftLineCount"] = draftLines.Count;
                continue;
            }

            if (KeepItem(toolName, property.Key))
            {
                JsonNode? value = CopyValue(property.Value);
                if (value is not null)
                {
                    projected[property.Key] = value;
                }
            }
        }

        if (!projected.ContainsKey("orderabilityStatus")
            && projected["orderable"] is JsonValue orderable
            && orderable.TryGetValue(out bool? flag)
            && flag is bool known)
        {
            projected["orderabilityStatus"] = AssistantOrderability.FromDecision(known);
        }

        return projected;
    }

    private static JsonObject ProjectNested(string toolName, string name, JsonObject nested, int depth)
    {
        if (name is "wallet" or "credit")
        {
            var finance = new JsonObject();
            if (nested["status"] is JsonValue statusValue
                && statusValue.TryGetValue(out string? sourceStatus)
                && string.Equals(sourceStatus, "unavailable", StringComparison.OrdinalIgnoreCase))
            {
                finance["status"] = "unavailable";
                if (nested["reason"] is JsonNode reason)
                {
                    finance["reason"] = CopyValue(reason);
                }

                return finance;
            }

            if (nested["detail"] is JsonNode detail)
            {
                finance["status"] = "unavailable";
                finance["reason"] = CopyValue(detail);
                return finance;
            }

            finance["status"] = "ok";
            foreach (string key in new[] { "balanceMinorUnits", "availableMinorUnits", "limitMinorUnits", "committedMinorUnits", "reservedMinorUnits", "isActive", "currency" })
            {
                if (nested[key] is JsonNode value)
                {
                    finance[key] = CopyValue(value);
                }
            }

            return finance;
        }

        return ProjectItem(toolName, name, nested, depth + 1);
    }

    private static JsonNode ProjectNestedJson(string toolName, JsonNode nested, int depth)
    {
        if (nested is JsonArray array)
        {
            return ProjectArray(toolName, "items", array, depth);
        }

        if (nested is JsonObject obj)
        {
            return Project(toolName, obj, argumentsJson: null, depth);
        }

        return CopyValue(nested) ?? JsonValue.Create((string?)null)!;
    }

    private static bool Keep(string toolName, string key)
    {
        if (key is "cartId" or "orderId" or "orderNumber" or "vendorBranchId" or "productId" or "offerId" or "visitId"
            or "memoryId" or "currency" or "unit" or "quantity" or "payableMinorUnits" or "subtotalMinorUnits"
            or "discountMinorUnits" or "taxMinorUnits" or "totalMinorUnits" or "totalAmount" or "createdAtUtc"
            or "sampleSufficient" or "independentStoreCount" or "generatedCount" or "detectedCount"
            or "skippedExistingCount" or "template" or "sent" or "scheduled" or "periodDays"
            or "requiresVendorBranch" or "cartStatus" or "added" or "skipped")
        {
            return true;
        }

        return toolName switch
        {
            "get_wallet_and_credit" => key is "source" or "observedAtUtc" or "currencyConfirmed",
            "get_credit_terms" => key is "availableMinorUnits" or "limitMinorUnits" or "committedMinorUnits" or "reservedMinorUnits" or "currencyConfirmed" or "settlementDueDate",
            "get_neighbourhood_basket" => key is "sampleSufficient" or "appliedRadiusKilometers",
            "schedule_visit_followup" => key is "template" or "sent" or "scheduled" or "recipient" or "sentToOtherCustomer",
            "propose_customer_memory" => key is "memoryId" or "status" or "category" or "replayed",
            "get_daily_briefing" => key is "briefingDate" or "localDate",
            "get_visit_plan" => key is "localDate",
            "request_credit_offer" => key is "trackingId" or "termsDays" or "financeCaseOpened" or "managerApprovalSent" or "replayed",
            "apply_personalized_offer" or "reject_personalized_offer" or "complete_scheduled_visit" => key is "emptyBody" or "cartStatus",
            _ => key is "name" or "title" or "price" or "finalUnitPrice" or "discountConfirmed" or "discountPercent"
                or "orderabilityStatus" or "group" or "suggestionReason" or "requestedQuantity" or "addedQuantity"
                or "baseQuantity" or "requiredQuantity" or "existingCartQuantity" or "pricedQuantity"
        };
    }

    private static bool KeepItem(string toolName, string key) =>
        key is "productId" or "vendorProductId" or "vendorBranchId" or "name" or "title" or "brand" or "sku"
            or "status" or "reason" or "reasonCode" or "quantity" or "requestedQuantity" or "addedQuantity"
            or "confirmedQuantity" or "unit" or "currency" or "price" or "finalUnitPrice" or "amount"
            or "amountMinorUnits" or "totalAmount" or "payableMinorUnits" or "subtotalMinorUnits"
            or "discountMinorUnits" or "taxMinorUnits" or "discountPercent" or "discountConfirmed"
            or "discountPotential" or "orderable" or "orderabilityStatus" or "group" or "suggestionReason"
            or "baseQuantity" or "requiredQuantity" or "existingCartQuantity" or "pricedQuantity"
            or "seenIn" or "occasionCount" or "suggestedQuantity" or "targetQuantity" or "currentQuantity"
            or "approvalStatus" or "offerKind" or "expiresAtUtc" or "createdAtUtc" or "visitDate"
            or "storeName" or "sequence" or "expectedAtUtc" or "isActive" or "isPublished"
            or "briefingDate" or "maxDiscountPercent" or "revenueTarget" or "suggestionId"
            or "suggestionKind" or "additionalPayableMinorUnits" or "additionalPurchaseGrossMinorUnits"
            or "incrementalSavingsGrossMinorUnits" or "productName" or "orderNumber" or "orderId"
            or "availability" or "optionId" or "discountId" or "tierMinimum" or "basis" or "selectedOptionId"
            or "draftLineCount" or "category" or "value" or "startsAtUtc" or "endsAtUtc"
        || toolName == "list_incoming_stock" && key == "expectedAtUtc";

    private static bool IsCollection(string toolName, string key) =>
        key is "items" or "products" or "results" or "lines" or "added" or "skipped" or "offers"
            or "hints" or "opportunities" or "orders" or "substitutes" or "alternatives" or "visits"
            or "missions" or "suggestions" or "actions" or "vendorBranches" or "volumeGifts" or "options"
            or "draftLines" or "groups"
        || toolName == "get_cart_discount_suggestions" && key == "suggestions";

    private static bool IsNested(string toolName, string key) =>
        key is "wallet" or "credit" or "product" or "result" or "cart" or "orders"
        || toolName == "preview_checkout" && key is "cart";

    private static bool IsNestedJsonField(string key) =>
        key is "result" or "typicalBasket" or "promotions" or "draftLinesJson";

    private static bool Drop(string key) =>
        StockQuantityFields.Contains(key) || SecretFields.Contains(key);

    private static bool HasLongText(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            return obj.Any(property => HasLongText(property.Value));
        }

        if (node is JsonArray array)
        {
            return array.Any(HasLongText);
        }

        return node is JsonValue value
            && value.TryGetValue(out string? text)
            && text is not null
            && text.Length > MaxStringLength;
    }

    private static bool HasBusinessPayload(JsonObject target) =>
        target.ContainsKey("items")
        || target.ContainsKey("cartId")
        || target.ContainsKey("suggestions")
        || target.ContainsKey("wallet")
        || target.ContainsKey("credit")
        || target.ContainsKey("visits")
        || target.ContainsKey("offers");

    private static void AddRequested(JsonObject target, string? argumentsJson)
    {
        if (!TryParseNode(argumentsJson, out JsonNode? node) || node is not JsonObject arguments)
        {
            return;
        }

        var requested = new JsonObject();
        foreach (string key in new[] { "product_id", "productId", "quantity", "unit", "order_number", "orderNumber", "visit_id", "visitId", "offer_id", "offerId" })
        {
            if (arguments[key] is JsonNode value)
            {
                requested[key] = CopyValue(value);
            }
        }

        if (requested.Count > 0)
        {
            target["requested"] = requested;
        }
    }

    private static void Fit(JsonObject target)
    {
        if (target.ToJsonString().Length <= MaxOutputLength)
        {
            return;
        }

        ShrinkText(target, MaxStringLength);
        target["truncated"] = true;
    }

    private static void ShrinkText(JsonNode? node, int limit)
    {
        if (node is JsonObject obj)
        {
            foreach (KeyValuePair<string, JsonNode?> property in obj.ToArray())
            {
                if (property.Value is JsonValue value && value.TryGetValue(out string? text) && text is not null && text.Length > limit)
                {
                    obj[property.Key] = text[..limit];
                }
                else
                {
                    ShrinkText(property.Value, limit);
                }
            }
        }
        else if (node is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                ShrinkText(item, limit);
            }
        }
    }

    private static void KeepEssential(JsonObject target)
    {
        string[] drop = ["name", "title", "message", "detail", "summary", "brand", "suggestionReason"];
        foreach (string key in drop)
        {
            target.Remove(key);
        }

        foreach (KeyValuePair<string, JsonNode?> property in target.ToArray())
        {
            if (property.Value is JsonArray array)
            {
                foreach (JsonNode? item in array)
                {
                    if (item is JsonObject row)
                    {
                        foreach (string key in drop)
                        {
                            row.Remove(key);
                        }
                    }
                }
            }
        }
    }

    private static JsonNode? CopyValue(JsonNode? value)
    {
        if (value is JsonValue jsonValue && jsonValue.TryGetValue(out string? text))
        {
            return JsonValue.Create(text is null || text.Length <= MaxStringLength ? text : text[..MaxStringLength]);
        }

        return value?.DeepClone();
    }

    private static void CopyGuid(JsonObject source, JsonObject target, string dest, params string[] names)
    {
        foreach (string name in names)
        {
            if (source[name] is JsonValue value && value.TryGetValue(out string? text) && Guid.TryParse(text, out Guid id) && id != Guid.Empty)
            {
                target[dest] = id.ToString();
                return;
            }
        }
    }

    private static void CopyText(JsonObject source, JsonObject target, string dest, params string[] names)
    {
        foreach (string name in names)
        {
            if (source[name] is JsonNode value)
            {
                target[dest] = CopyValue(value);
                return;
            }
        }
    }

    private static string NoBody(string toolName, string? argumentsJson)
    {
        var target = new JsonObject
        {
            ["tool"] = toolName,
            ["success"] = true,
            ["status"] = toolName == "reject_personalized_offer" ? "rejected" : "accepted",
            ["emptyBody"] = true
        };
        if (TryParseNode(argumentsJson, out JsonNode? node) && node is JsonObject arguments)
        {
            CopyGuid(arguments, target, "offerId", "offer_id", "offerId");
            CopyGuid(arguments, target, "visitId", "visit_id", "visitId");
        }

        return target.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    private static string Unverified(string toolName, string reason) =>
        JsonSerializer.Serialize(new { tool = toolName, status = "unverified", reason });

    private static bool TryParseNode(string? json, out JsonNode? value)
    {
        try
        {
            value = string.IsNullOrWhiteSpace(json) ? null : JsonNode.Parse(json);
            return value is not null;
        }
        catch (JsonException)
        {
            value = null;
            return false;
        }
    }
}
