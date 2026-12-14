namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

/// <summary>Light sort-key row for the global storefront ordering (no card composition).</summary>
internal sealed record StorefrontOrderRow(
    Guid Id,
    string Name,
    decimal BasePrice,
    int MinOrderQuantity,
    int PackSize,
    int MaxOrderQuantity = 0);

/// <summary>
/// Global category-list ordering, applied to the whole filtered result before
/// paging: in-stock products first, products with unknown stock state next,
/// and definitely out-of-stock products last. The selected sort applies inside
/// each stock group and ProductId is the final tie-breaker, so page boundaries
/// never repeat or drop a product. Price ordering uses the catalog
/// <see cref="StorefrontOrderRow.BasePrice"/> (the basis the API has always
/// sorted by), not the per-customer display price.
/// </summary>
internal static class StorefrontOrdering
{
    public const int InStockGroup = 0;
    public const int UnknownStockGroup = 1;
    public const int OutOfStockGroup = 2;

    /// <summary>
    /// Maps card <c>InStock</c> to the same buckets as the category list:
    /// true → in stock, null → unknown, false → out of stock (last).
    /// </summary>
    public static int StockGroup(bool? inStock) => inStock switch
    {
        true => InStockGroup,
        false => OutOfStockGroup,
        null => UnknownStockGroup
    };

    public static Guid[] Order(
        IReadOnlyList<StorefrontOrderRow> rows,
        IReadOnlyDictionary<Guid, int> stockGroups,
        bool sortByPrice,
        bool sortPriceDescending)
    {
        IOrderedEnumerable<StorefrontOrderRow> ordered = rows
            .OrderBy(row => stockGroups.GetValueOrDefault(row.Id, UnknownStockGroup));
        ordered = ApplySelectedSort(ordered, sortByPrice, sortPriceDescending);
        return [.. ordered.ThenBy(row => row.Id).Select(row => row.Id)];
    }

    /// <summary>
    /// Stock-first reordering that keeps the caller's relative product order
    /// inside each stock group (used for discount-ranked amazing candidates).
    /// </summary>
    public static Guid[] OrderPreservingInput(
        IReadOnlyList<Guid> inputOrder,
        IReadOnlyDictionary<Guid, int> stockGroups)
    {
        var index = inputOrder
            .Select((id, position) => (id, position))
            .GroupBy(pair => pair.id)
            .ToDictionary(group => group.Key, group => group.First().position);

        return
        [
            .. inputOrder
                .Distinct()
                .OrderBy(id => stockGroups.GetValueOrDefault(id, UnknownStockGroup))
                .ThenBy(id => index.GetValueOrDefault(id, int.MaxValue))
                .ThenBy(id => id)
        ];
    }

    private static IOrderedEnumerable<StorefrontOrderRow> ApplySelectedSort(
        IOrderedEnumerable<StorefrontOrderRow> ordered,
        bool sortByPrice,
        bool sortPriceDescending)
    {
        if (!sortByPrice)
        {
            return ordered.ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase);
        }

        return sortPriceDescending
            ? ordered.ThenByDescending(row => row.BasePrice)
            : ordered.ThenBy(row => row.BasePrice);
    }
}
