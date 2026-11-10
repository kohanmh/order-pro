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
        var nodes = allCategories.Values
            .Concat(productCategories)
            .DistinctBy(x => x.Id)
            .ToDictionary(
                x => x.Id,
                x => new TaxCategoryNode(x.Id, x.Name, x.ParentId, x.TaxRateId, x.IsActive));
        var rates = activeTaxRates.Values.ToDictionary(
            x => x.Id,
            x => new TaxRateCandidate(x.Id, x.Name, x.Percent, x.IsDefault, x.IsActive, x.CreatedAtUtc));

        return Resolve(product.TaxRateId, productCategories.Select(x => x.Id), nodes, rates)?.Rate.Percent ?? 0m;
    }

    /// <summary>
    /// Product rate first, then the deepest active category (memberships and their ancestors) with an active rate,
    /// then the oldest active default rate. Equal-depth categories are ordered by name (ordinal), then id.
    /// Inactive rates are never used; inactive assigned categories are skipped.
    /// </summary>
    public static EffectiveTaxRate? Resolve(
        Guid? productTaxRateId,
        IEnumerable<Guid> assignedCategoryIds,
        IReadOnlyDictionary<Guid, TaxCategoryNode> categories,
        IReadOnlyDictionary<Guid, TaxRateCandidate> taxRates)
    {
        if (productTaxRateId is Guid productRateId
            && TryGetActiveRate(taxRates, productRateId, out TaxRateCandidate? productRate))
        {
            return new EffectiveTaxRate(productRate, TaxRateSource.Product, null);
        }

        EffectiveTaxRate? categoryRate = ResolveFromCategories(assignedCategoryIds, categories, taxRates);
        if (categoryRate is not null)
        {
            return categoryRate;
        }

        TaxRateCandidate? defaultRate = taxRates.Values
            .Where(x => x.IsActive && x.IsDefault)
            .OrderBy(x => x.CreatedAtUtc)
            .ThenBy(x => x.Id)
            .FirstOrDefault();

        return defaultRate is null ? null : new EffectiveTaxRate(defaultRate, TaxRateSource.Default, null);
    }

    public static decimal CalculateLineTax(decimal taxableAmount, decimal percent)
    {
        if (taxableAmount <= 0 || percent <= 0)
        {
            return 0m;
        }

        return decimal.Round(taxableAmount * percent / 100m, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Catalog list prices are tax-inclusive when <paramref name="percent"/> &gt; 0.
    /// Strip tax at 2 decimal places (AwayFromZero) — same scale as
    /// <see cref="CalculateLineTax"/> and Pricing/Ordering display helpers.
    /// Do not round the exclusive base to whole rials before re-applying tax;
    /// that invents drift (1,170,000 @ 7% → 1,170,000.06).
    /// </summary>
    public static decimal NetFromGross(decimal grossAmount, decimal percent)
    {
        if (grossAmount <= 0 || percent <= 0)
        {
            return grossAmount < 0 ? 0m : grossAmount;
        }

        return decimal.Round(grossAmount * 100m / (100m + percent), 2, MidpointRounding.AwayFromZero);
    }

    private static EffectiveTaxRate? ResolveFromCategories(
        IEnumerable<Guid> assignedCategoryIds,
        IReadOnlyDictionary<Guid, TaxCategoryNode> categories,
        IReadOnlyDictionary<Guid, TaxRateCandidate> taxRates)
    {
        EffectiveTaxRate? best = null;
        int bestDepth = -1;
        var inspected = new HashSet<Guid>();

        IEnumerable<TaxCategoryNode> candidates = assignedCategoryIds
            .Select(id => categories.GetValueOrDefault(id))
            .OfType<TaxCategoryNode>()
            .Where(x => x.IsActive)
            .SelectMany(x => SelfAndAncestors(x, categories))
            .Where(x => inspected.Add(x.Id));

        foreach (TaxCategoryNode category in candidates)
        {
            if (category.TaxRateId is not Guid rateId
                || !TryGetActiveRate(taxRates, rateId, out TaxRateCandidate? rate))
            {
                continue;
            }

            int depth = SelfAndAncestors(category, categories).Count() - 1;
            if (best is null || depth > bestDepth || depth == bestDepth && Precedes(category, best.Category!))
            {
                best = new EffectiveTaxRate(rate, TaxRateSource.Category, category);
                bestDepth = depth;
            }
        }

        return best;
    }

    private static bool Precedes(TaxCategoryNode candidate, TaxCategoryNode current)
    {
        int byName = string.CompareOrdinal(candidate.Name, current.Name);
        return byName < 0 || byName == 0 && candidate.Id.CompareTo(current.Id) < 0;
    }

    private static IEnumerable<TaxCategoryNode> SelfAndAncestors(
        TaxCategoryNode category,
        IReadOnlyDictionary<Guid, TaxCategoryNode> categories)
    {
        var visited = new HashSet<Guid>();
        TaxCategoryNode? current = category;
        while (current is not null && visited.Add(current.Id))
        {
            yield return current;
            current = current.ParentId is Guid parentId ? categories.GetValueOrDefault(parentId) : null;
        }
    }

    private static bool TryGetActiveRate(
        IReadOnlyDictionary<Guid, TaxRateCandidate> taxRates,
        Guid id,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out TaxRateCandidate? rate)
    {
        rate = taxRates.TryGetValue(id, out TaxRateCandidate? found) && found.IsActive ? found : null;
        return rate is not null;
    }
}
