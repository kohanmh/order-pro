using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Domain.TaxRates;

public static class TaxPolicy
{
    public static decimal ResolvePercent(
        Product product,
        IReadOnlyCollection<Category> productCategories,
        IReadOnlyDictionary<Guid, Category> allCategories,
        IReadOnlyDictionary<Guid, TaxRate> activeTaxRates)
    {
        if (product.TaxRateId.HasValue && activeTaxRates.TryGetValue(product.TaxRateId.Value, out TaxRate? productRate))
        {
            return productRate.Percent;
        }

        var categoryRates = new Dictionary<Guid, (int Depth, decimal Percent)>();
        foreach (Category assigned in productCategories)
        {
            Category? current = assigned;
            var visited = new HashSet<Guid>();
            while (current is not null && visited.Add(current.Id))
            {
                if (current.TaxRateId.HasValue && activeTaxRates.TryGetValue(current.TaxRateId.Value, out TaxRate? rate))
                {
                    categoryRates[current.Id] = (HierarchyDepth(current, allCategories), rate.Percent);
                }

                if (!current.ParentId.HasValue || !allCategories.TryGetValue(current.ParentId.Value, out current))
                {
                    break;
                }
            }
        }

        decimal? categoryRate = categoryRates.Values
            .OrderByDescending(x => x.Depth)
            .Select(x => (decimal?)x.Percent)
            .FirstOrDefault();

        if (categoryRate.HasValue)
        {
            return categoryRate.Value;
        }

        return activeTaxRates.Values
            .Where(x => x.IsDefault)
            .OrderBy(x => x.CreatedAtUtc)
            .Select(x => x.Percent)
            .FirstOrDefault();
    }

    public static decimal CalculateLineTax(decimal taxableAmount, decimal percent)
    {
        if (taxableAmount <= 0 || percent <= 0)
        {
            return 0m;
        }

        return decimal.Round(taxableAmount * percent / 100m, 2, MidpointRounding.AwayFromZero);
    }

    private static int HierarchyDepth(Category category, IReadOnlyDictionary<Guid, Category> allCategories)
    {
        int depth = 0;
        Category current = category;
        var visited = new HashSet<Guid> { current.Id };
        while (current.ParentId.HasValue
            && allCategories.TryGetValue(current.ParentId.Value, out Category? parent)
            && visited.Add(parent.Id))
        {
            depth++;
            current = parent;
        }

        return depth;
    }
}
