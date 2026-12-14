using System.Text.Json;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal static class DiscountSuggestionQuoteDeduplication
{
    internal static (DiscountQuoteAlternative[] Distinct, IReadOnlyDictionary<Guid, Guid> Keys) Deduplicate(
        IReadOnlyList<DiscountQuoteAlternative> alternatives)
    {
        var byLines = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var keys = new Dictionary<Guid, Guid>();
        var distinct = new List<DiscountQuoteAlternative>();
        foreach (DiscountQuoteAlternative alternative in alternatives)
        {
            string signature = JsonSerializer.Serialize(alternative.Lines);
            if (!byLines.TryGetValue(signature, out Guid canonicalKey))
            {
                if (keys.ContainsKey(alternative.Key))
                {
                    throw new InvalidOperationException(
                        $"Discount suggestion quote key '{alternative.Key:D}' maps to conflicting line signatures.");
                }

                canonicalKey = alternative.Key;
                byLines.Add(signature, canonicalKey);
                distinct.Add(alternative);
            }
            else if (keys.TryGetValue(alternative.Key, out Guid existingCanonical)
                && existingCanonical != canonicalKey)
            {
                throw new InvalidOperationException(
                    $"Discount suggestion quote key '{alternative.Key:D}' maps to conflicting line signatures.");
            }

            keys[alternative.Key] = canonicalKey;
        }

        return ([.. distinct], keys);
    }
}
