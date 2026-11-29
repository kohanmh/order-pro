using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage;

internal static class HomepageCardSelection
{
    public static bool AllSectionsFilled(
        IReadOnlyDictionary<Guid, int> limits,
        IReadOnlyDictionary<Guid, Guid[]> candidates,
        IReadOnlyDictionary<Guid, ProductCardResponse> cards,
        IReadOnlySet<Guid> processed) =>
        limits.All(limit => SectionFilled(candidates[limit.Key], Math.Max(1, limit.Value), cards, processed));

    private static bool SectionFilled(
        IReadOnlyList<Guid> ids,
        int limit,
        IReadOnlyDictionary<Guid, ProductCardResponse> cards,
        IReadOnlySet<Guid> processed)
    {
        int selected = 0;
        bool pendingEarlier = false;
        foreach (Guid id in ids)
        {
            if (cards.ContainsKey(id))
            {
                selected++;
                if (selected >= limit)
                {
                    return !pendingEarlier;
                }
            }
            else if (!processed.Contains(id))
            {
                pendingEarlier = true;
            }
        }

        return false;
    }

    public static IReadOnlyList<ProductCardResponse> Select(
        IReadOnlyList<Guid> ids,
        int maxProducts,
        IReadOnlyDictionary<Guid, ProductCardResponse> cards,
        bool scoped)
    {
        var selected = new List<ProductCardResponse>();
        foreach (Guid id in ids)
        {
            if (!cards.TryGetValue(id, out ProductCardResponse? card))
            {
                continue;
            }

            selected.Add(scoped ? card with { InStock = true } : card);
            if (selected.Count >= Math.Max(1, maxProducts))
            {
                break;
            }
        }

        return selected;
    }
}
