using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage;

internal static class HomepageCardSelection
{
    public static bool AllSectionsFilled(
        IReadOnlyDictionary<Guid, int> limits,
        IReadOnlyDictionary<Guid, Guid[]> candidates,
        IReadOnlyDictionary<Guid, ProductCardResponse> cards) =>
        limits.All(limit => candidates[limit.Key].Count(cards.ContainsKey) >= Math.Max(1, limit.Value));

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
