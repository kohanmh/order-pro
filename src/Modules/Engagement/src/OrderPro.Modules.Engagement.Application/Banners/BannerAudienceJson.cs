using System.Text.Json;

namespace OrderPro.Modules.Engagement.Application.Banners;

internal static class BannerAudienceJson
{
    public static bool IsUniversal(string? json)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return true;
            }

            return !HasIds(root, "customerIds") && !HasIds(root, "customerCategoryIds");
        }
        catch (JsonException)
        {
            return true;
        }
    }

    /// <summary>
    /// Universal banners are visible to everyone. Targeted banners require a matching
    /// customer id or overlapping customer category (OR), matching Django Banner M2M.
    /// </summary>
    public static bool Matches(
        string? json,
        Guid? customerId,
        IReadOnlyCollection<Guid>? customerCategoryIds)
    {
        Guid resolvedCustomerId = customerId ?? Guid.Empty;
        bool hasCustomer = resolvedCustomerId != Guid.Empty;
        bool hasCategories = customerCategoryIds is { Count: > 0 };
        if (!hasCustomer && !hasCategories)
        {
            return true;
        }

        if (IsUniversal(json))
        {
            return true;
        }

        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            JsonElement root = document.RootElement;
            Guid[] customers = ReadIds(root, "customerIds");
            Guid[] categories = ReadIds(root, "customerCategoryIds");

            if (hasCustomer && customers.Contains(resolvedCustomerId))
            {
                return true;
            }

            if (customerCategoryIds is { Count: > 0 } && categories.Length > 0)
            {
                return categories.Any(customerCategoryIds.Contains);
            }

            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool HasIds(JsonElement root, string name) => ReadIds(root, name).Length > 0;

    private static Guid[] ReadIds(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var ids = new List<Guid>();
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.TryGetGuid(out Guid id) && id != Guid.Empty)
            {
                ids.Add(id);
            }
        }

        return [.. ids];
    }
}
