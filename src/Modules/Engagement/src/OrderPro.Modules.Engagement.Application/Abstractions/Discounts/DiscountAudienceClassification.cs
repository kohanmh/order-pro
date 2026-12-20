namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

/// <summary>
/// Maps a combined restricted/matched audience query onto the two distinct
/// outcomes: no customer restriction, versus a restriction the current
/// customer does not satisfy. Absence of the current customer row is never
/// treated as a public scheme.
/// </summary>
internal static class DiscountAudienceClassification
{
    internal readonly record struct AudienceRow(Guid DiscountId, bool CustomerMatched);

    public static IReadOnlyDictionary<Guid, bool> FromRestrictedRows(
        IReadOnlyCollection<Guid> candidateDiscountIds,
        IEnumerable<AudienceRow> restrictedRows)
    {
        var restricted = new Dictionary<Guid, bool>();
        foreach (AudienceRow row in restrictedRows)
        {
            if (row.DiscountId == Guid.Empty)
            {
                continue;
            }

            restricted[row.DiscountId] = restricted.TryGetValue(row.DiscountId, out bool matched)
                ? matched || row.CustomerMatched
                : row.CustomerMatched;
        }

        var result = new Dictionary<Guid, bool>();
        foreach (Guid discountId in candidateDiscountIds)
        {
            if (discountId == Guid.Empty)
            {
                continue;
            }

            if (restricted.TryGetValue(discountId, out bool customerMatched))
            {
                result[discountId] = customerMatched;
            }
        }

        return result;
    }

    public static bool IsPublic(IReadOnlyDictionary<Guid, bool> audience, Guid discountId) =>
        !audience.ContainsKey(discountId);

    public static bool IsEligible(IReadOnlyDictionary<Guid, bool> audience, Guid discountId) =>
        !audience.TryGetValue(discountId, out bool matched) || matched;
}
