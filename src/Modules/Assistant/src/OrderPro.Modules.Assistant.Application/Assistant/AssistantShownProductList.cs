using System.Text.Json;

namespace OrderPro.Modules.Assistant.Application.Assistant;

internal sealed record ShownProductEntry(
    Guid ProductId,
    int DisplayOrder,
    string? Name,
    bool? Orderable,
    string? GroupKey = null,
    int ListGeneration = 0);

internal static class AssistantShownProductList
{
    private static readonly HashSet<string> ListTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "search_products",
        "browse_catalog",
        "suggest_substitutes",
        "get_product_prices"
    };

    private static readonly HashSet<string> AvailabilityTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "check_availability"
    };

    internal static IReadOnlyList<ShownProductEntry> FromHistory(
        IReadOnlyList<ConversationMessage> history)
    {
        var byId = new Dictionary<Guid, ShownProductEntry>();
        int order = 0;
        int listGeneration = 0;
        foreach (ConversationMessage message in history)
        {
            if (message.Role != MessageRole.Tool
                || string.IsNullOrWhiteSpace(message.ToolName)
                || string.IsNullOrWhiteSpace(message.ToolResultJson))
            {
                continue;
            }

            if (ListTools.Contains(message.ToolName))
            {
                listGeneration++;
                foreach ((Guid productId, string? name, string? group, bool? orderable) in ReadListedProducts(message.ToolResultJson))
                {
                    byId[productId] = new ShownProductEntry(
                        productId,
                        order++,
                        name,
                        orderable,
                        group,
                        listGeneration);
                }
            }
            else if (AvailabilityTools.Contains(message.ToolName))
            {
                foreach ((Guid productId, string? name, bool orderable) in ReadAvailability(message.ToolResultJson))
                {
                    if (byId.TryGetValue(productId, out ShownProductEntry existing))
                    {
                        string? resolvedName = string.IsNullOrWhiteSpace(name) ? existing.Name : name;
                        byId[productId] = existing with { Name = resolvedName, Orderable = orderable };
                    }
                    else
                    {
                        byId[productId] = new ShownProductEntry(productId, order++, name, orderable, null, listGeneration);
                    }
                }
            }
        }

        return [.. byId.Values.OrderBy(item => item.DisplayOrder)];
    }

    /// <summary>
    /// Default referent for «از همه»: only the latest search/browse/substitutes list generation.
    /// </summary>
    internal static IReadOnlyList<ShownProductEntry> LatestList(IReadOnlyList<ShownProductEntry> shown)
    {
        if (shown.Count == 0)
        {
            return shown;
        }

        int generation = shown.Max(item => item.ListGeneration);
        if (generation <= 0)
        {
            return shown;
        }

        return [.. shown.Where(item => item.ListGeneration == generation).OrderBy(item => item.DisplayOrder)];
    }

    internal static HashSet<Guid> AllowedIds(IReadOnlyList<ShownProductEntry> shown) =>
        [.. LatestList(shown).Select(item => item.ProductId)];

    internal static HashSet<Guid> OrderableIds(IReadOnlyList<ShownProductEntry> shown) =>
        [
            .. LatestList(shown)
                .Where(item => item.Orderable == true)
                .Select(item => item.ProductId)
        ];

    private static IEnumerable<(Guid ProductId, string? Name, string? Group, bool? Orderable)> ReadListedProducts(string json)
    {
        if (!TryParseRoot(json, out JsonElement root))
        {
            yield break;
        }

        foreach (JsonElement item in EnumerateItems(root))
        {
            if (TryReadGuid(item, out Guid id, "productId", "product_id", "id"))
            {
                bool? orderable = null;
                if (item.TryGetProperty("orderable", out JsonElement flag))
                {
                    if (flag.ValueKind == JsonValueKind.True)
                    {
                        orderable = true;
                    }
                    else if (flag.ValueKind == JsonValueKind.False)
                    {
                        orderable = false;
                    }
                }
                else if (item.TryGetProperty("orderabilityStatus", out JsonElement status)
                    && status.ValueKind == JsonValueKind.String)
                {
                    orderable = string.Equals(
                        status.GetString(),
                        AssistantOrderability.OrderableForRequested,
                        StringComparison.OrdinalIgnoreCase);
                }

                yield return (
                    id,
                    ReadString(item, "name") ?? ReadString(item, "title"),
                    ReadString(item, "group") ?? ReadString(item, "groupKey"),
                    orderable);
            }
        }
    }

    private static IEnumerable<(Guid ProductId, string? Name, bool Orderable)> ReadAvailability(string json)
    {
        if (!TryParseRoot(json, out JsonElement root))
        {
            yield break;
        }

        if (root.TryGetProperty("items", out JsonElement items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (!TryReadGuid(item, out Guid id, "productId", "product_id"))
                {
                    continue;
                }

                yield return (id, ReadString(item, "name"), IsOrderable(item));
            }

            yield break;
        }

        if (TryReadGuid(root, out Guid productId, "productId", "product_id"))
        {
            yield return (productId, ReadString(root, "name"), IsOrderable(root));
        }
    }

    private static bool IsOrderable(JsonElement item)
    {
        if (item.TryGetProperty("orderabilityStatus", out JsonElement status)
            && status.ValueKind == JsonValueKind.String)
        {
            return string.Equals(
                status.GetString(),
                AssistantOrderability.OrderableForRequested,
                StringComparison.OrdinalIgnoreCase);
        }

        if (item.TryGetProperty("orderable", out JsonElement orderable))
        {
            if (orderable.ValueKind == JsonValueKind.True)
            {
                return true;
            }

            if (orderable.ValueKind == JsonValueKind.False)
            {
                return false;
            }
        }

        if (item.TryGetProperty("status", out JsonElement legacy)
            && legacy.ValueKind == JsonValueKind.String
            && string.Equals(legacy.GetString(), "orderable", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return item.TryGetProperty("inStock", out JsonElement inStock) && inStock.ValueKind == JsonValueKind.True;
    }

    private static IEnumerable<JsonElement> EnumerateItems(JsonElement root)
    {
        if (root.TryGetProperty("items", out JsonElement items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in items.EnumerateArray())
            {
                yield return item;
            }
        }

        if (root.TryGetProperty("substitutes", out JsonElement substitutes)
            && substitutes.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in substitutes.EnumerateArray())
            {
                yield return item;
            }
        }
    }

    private static bool TryParseRoot(string json, out JsonElement root)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            root = document.RootElement.Clone();
            return true;
        }
        catch (JsonException)
        {
            root = default;
            return false;
        }
    }

    private static bool TryReadGuid(JsonElement element, out Guid id, params string[] names)
    {
        foreach (string name in names)
        {
            if (element.TryGetProperty(name, out JsonElement value)
                && value.ValueKind == JsonValueKind.String
                && Guid.TryParse(value.GetString(), out id)
                && id != Guid.Empty)
            {
                return true;
            }
        }

        id = Guid.Empty;
        return false;
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
