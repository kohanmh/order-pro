using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class TierProductConditionEvaluator
{
    public static IReadOnlyList<TierProductEvaluation> Evaluate(
        IReadOnlyList<DiscountTierProduct> products,
        IReadOnlyDictionary<Guid, AggregatedTierProduct> purchases)
    {
        var evaluations = new List<TierProductEvaluation>(products.Count);
        foreach (DiscountTierProduct product in products)
        {
            purchases.TryGetValue(product.ProductId, out AggregatedTierProduct? purchase);
            long actual = purchase?.ActualQuantity ?? 0;
            IReadOnlyList<Guid> lineIds = purchase?.LineIds ?? [];
            TierProductStatus status = ResolveStatus(product, actual);
            long toAdd = Math.Max(0, (product.MinQuantity ?? 1) - actual);
            long toReduce = product.MaxQuantity is int maximum
                ? Math.Max(0, actual - maximum)
                : 0;
            evaluations.Add(new TierProductEvaluation(
                product.ProductId,
                product.IsRequired,
                product.MinQuantity,
                product.MaxQuantity,
                actual,
                toAdd,
                toReduce,
                status,
                lineIds));
        }

        return evaluations;
    }

    public static Dictionary<Guid, AggregatedTierProduct> Aggregate(
        IReadOnlyList<DiscountTierProduct> products,
        IReadOnlyList<DiscountLine> scope)
    {
        HashSet<Guid> productSet = [.. products.Select(product => product.ProductId)];
        var purchases = new Dictionary<Guid, AggregatedTierProduct>();
        foreach (DiscountLine line in scope)
        {
            if (line.ProductId == Guid.Empty
                || line.Quantity <= 0
                || !productSet.Contains(line.ProductId))
            {
                continue;
            }

            if (!purchases.TryGetValue(line.ProductId, out AggregatedTierProduct? current))
            {
                current = new AggregatedTierProduct(line.ProductId);
                purchases[line.ProductId] = current;
            }

            current.Add(line);
        }

        return purchases;
    }

    private static TierProductStatus ResolveStatus(DiscountTierProduct product, long actual)
    {
        if (product.ProductId == Guid.Empty
            || product.MinQuantity is int min && min <= 0
            || product.MaxQuantity is int max && max <= 0
            || product.MinQuantity is int lower && product.MaxQuantity is int upper && lower > upper)
        {
            return TierProductStatus.InvalidConfiguration;
        }

        if (actual <= 0)
        {
            return TierProductStatus.Absent;
        }

        if (product.MinQuantity is int minimum && actual < minimum)
        {
            return TierProductStatus.BelowMinimum;
        }

        if (product.MaxQuantity is int ceiling && actual > ceiling)
        {
            return TierProductStatus.AboveMaximum;
        }

        return TierProductStatus.Qualified;
    }
}

public sealed class AggregatedTierProduct
{
    private readonly List<Guid> _lineIds = [];
    private readonly List<DiscountLine> _lines = [];

    public AggregatedTierProduct(Guid productId)
    {
        ProductId = productId;
    }

    public Guid ProductId { get; }
    public long ActualQuantity { get; private set; }
    public IReadOnlyList<Guid> LineIds => _lineIds;
    public IReadOnlyList<DiscountLine> Lines => _lines;
    public int PiecesPerCarton { get; private set; }

    public void Add(DiscountLine line)
    {
        ActualQuantity = checked(ActualQuantity + line.Quantity);
        _lineIds.Add(line.ItemId);
        _lines.Add(line);
        if (PiecesPerCarton == 0)
        {
            PiecesPerCarton = line.PiecesPerCarton;
        }
        else if (line.PiecesPerCarton != PiecesPerCarton)
        {
            PiecesPerCarton = -1;
        }
    }
}
