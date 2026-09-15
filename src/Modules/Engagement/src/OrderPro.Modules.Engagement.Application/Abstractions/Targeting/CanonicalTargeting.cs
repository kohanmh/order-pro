using System.Text.Json;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Targeting;

internal sealed record DiscountTargetSets(
    HashSet<Guid> ProductIds,
    HashSet<Guid> CategoryIds,
    HashSet<Guid> CustomerIds,
    HashSet<Guid> CustomerCategoryIds,
    HashSet<Guid> StoreCategoryIds,
    HashSet<Guid> VendorIds);

internal static class CanonicalTargeting
{
    private static readonly string[] AudienceTargetProperties =
        ["customerIds", "customerCategoryIds", "storeCategoryIds"];

    public static string Serialize(
        IReadOnlyList<Guid>? categoryIds,
        IReadOnlyList<Guid>? productIds,
        IReadOnlyList<Guid>? customerIds,
        IReadOnlyList<Guid>? customerCategoryIds,
        IReadOnlyList<Guid>? storeCategoryIds,
        IReadOnlyList<Guid>? vendorIds,
        string? targetingJson)
    {
        bool hasTyped = categoryIds is not null
            || productIds is not null
            || customerIds is not null
            || customerCategoryIds is not null
            || storeCategoryIds is not null
            || vendorIds is not null;

        if (!hasTyped)
        {
            return string.IsNullOrWhiteSpace(targetingJson) ? "{}" : targetingJson;
        }

        return JsonSerializer.Serialize(new
        {
            categoryIds = IdentifierNormalizer.Normalize(categoryIds),
            productIds = IdentifierNormalizer.Normalize(productIds),
            customerIds = IdentifierNormalizer.Normalize(customerIds),
            customerCategoryIds = IdentifierNormalizer.Normalize(customerCategoryIds),
            storeCategoryIds = IdentifierNormalizer.Normalize(storeCategoryIds),
            vendorIds = IdentifierNormalizer.Normalize(vendorIds)
        });
    }

    public static DiscountTargetSets Parse(string? json)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Empty();
            }

            return new DiscountTargetSets(
                Read(root, "productIds"),
                Read(root, "categoryIds"),
                Read(root, "customerIds"),
                Read(root, "customerCategoryIds"),
                Read(root, "storeCategoryIds"),
                Read(root, "vendorIds"));
        }
        catch (JsonException)
        {
            return Empty();
        }
    }

    public static bool TryParseObject(string? json, out DiscountTargetSets targets)
    {
        targets = Empty();
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            targets = new DiscountTargetSets(
                Read(root, "productIds"),
                Read(root, "categoryIds"),
                Read(root, "customerIds"),
                Read(root, "customerCategoryIds"),
                Read(root, "storeCategoryIds"),
                Read(root, "vendorIds"));
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool HasUniversalAudience(string? json)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            JsonElement root = document.RootElement;
            return !AudienceTargetProperties.Any(name =>
                root.TryGetProperty(name, out JsonElement value)
                && value.ValueKind == JsonValueKind.Array
                && value.GetArrayLength() > 0);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static DiscountCandidate ToCandidate(Discount discount) =>
        ToCandidate(discount, discount.Tiers.ToArray());

    public static DiscountCandidate ToCandidate(Discount discount, IReadOnlyList<DiscountTier> tiers)
    {
        DiscountTargetSets targets = Parse(discount.TargetingJson);
        return new DiscountCandidate(
            discount,
            targets.ProductIds,
            targets.CategoryIds,
            targets.CustomerIds,
            targets.CustomerCategoryIds,
            targets.StoreCategoryIds,
            targets.VendorIds,
            tiers);
    }

    private static DiscountTargetSets Empty() =>
        new([], [], [], [], [], []);

    private static HashSet<Guid> Read(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var output = new HashSet<Guid>();
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String
                && Guid.TryParse(item.GetString(), out Guid id)
                && id != Guid.Empty)
            {
                output.Add(id);
            }
        }

        return output;
    }
}
