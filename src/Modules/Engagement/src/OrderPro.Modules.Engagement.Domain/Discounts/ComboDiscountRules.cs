namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record ComboDiscountRules(
    int MinimumDistinctProducts,
    int? MaximumDistinctProducts,
    ComboRewardScope RewardScope,
    IReadOnlyList<ComboProductCondition> Products,
    string? RewardKind = null,
    IReadOnlyList<ComboGiftOption>? GiftOptions = null)
{
    public bool IsGiftChoice => string.Equals(RewardKind, "GiftChoice", StringComparison.Ordinal);

    public bool IsValid(IReadOnlySet<Guid> productIds)
    {
        return Products is { Count: > 0 }
            && Products.Count == productIds.Count
            && Products.All(item => item is not null)
            && Products.Select(item => item.ProductId).ToHashSet().SetEquals(productIds)
            && MinimumDistinctProducts > 0
            && MinimumDistinctProducts <= Products.Count
            && (MaximumDistinctProducts is null || MaximumDistinctProducts >= MinimumDistinctProducts
                && MaximumDistinctProducts >= Products.Count(item => item.IsRequired))
            && Enum.IsDefined(RewardScope)
            && RewardKind is null or "Percent" or "FixedAmount" or "GiftChoice"
            && (IsGiftChoice
                ? GiftOptions is { Count: > 0 }
                    && GiftOptions.All(option => option is not null
                        && option.OptionId != Guid.Empty
                        && option.Items is { Count: > 0 }
                        && option.Items.All(item => item is not null
                            && item.ProductId != Guid.Empty
                            && item.Quantity > 0
                            && !string.IsNullOrWhiteSpace(item.Unit)
                            && item.Unit.Length <= 20))
                    && GiftOptions.Select(option => option.OptionId).Distinct().Count() == GiftOptions.Count
                : GiftOptions is null or { Count: 0 })
            && Products.All(item => item.Comparison switch
            {
                ComboQuantityComparison.AnyPositive => item.Quantity is null,
                ComboQuantityComparison.Exact or ComboQuantityComparison.AtLeast => item.Quantity > 0,
                _ => false
            });
    }

    public bool CanBeOffered(IReadOnlySet<Guid> offeredProductIds) =>
        Products.All(item => !item.IsRequired || offeredProductIds.Contains(item.ProductId))
        && Products.Count(item => offeredProductIds.Contains(item.ProductId)) >= MinimumDistinctProducts;

    public ComboQualification Evaluate(IEnumerable<DiscountLine> scope) =>
        Evaluate(scope.Select(line => (line.ProductId, line.Quantity)));

    public ComboQualification Evaluate(IEnumerable<(Guid ProductId, int Quantity)> scope)
    {
        var counts = scope.Where(line => line.Quantity > 0)
            .GroupBy(line => line.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(line => (long)line.Quantity));
        ComboProductProgress[] progress = [.. Products.Select(item => item.Check(counts.GetValueOrDefault(item.ProductId)))];
        int qualifiedCount = progress.Count(item => item.Status == ComboProductConditionStatus.Met);
        bool aboveMaximum = MaximumDistinctProducts is int maximum && qualifiedCount > maximum;
        bool requiredMet = progress.All(item => !item.IsRequired || item.Status == ComboProductConditionStatus.Met);
        return new ComboQualification(
            qualifiedCount, MinimumDistinctProducts, MaximumDistinctProducts,
            aboveMaximum, requiredMet, requiredMet && !aboveMaximum && qualifiedCount >= MinimumDistinctProducts, progress);
    }
}

public enum ComboRewardScope { QualifiedProducts = 0, AllPresentProducts = 1 }
public sealed record ComboGiftOption(Guid OptionId, IReadOnlyList<ComboGiftItem> Items);
public sealed record ComboGiftItem(Guid ProductId, int Quantity, string Unit);
public enum ComboQuantityComparison { AnyPositive = 0, Exact = 1, AtLeast = 2 }
public enum ComboProductConditionStatus { Met = 0, AddQuantity = 1, ReduceQuantity = 2 }

public sealed record ComboProductCondition(Guid ProductId, bool IsRequired, ComboQuantityComparison Comparison, int? Quantity)
{
    internal ComboProductProgress Check(long actual)
    {
        int target = Quantity ?? 1;
        ComboProductConditionStatus status = actual switch
        {
            _ when actual < target => ComboProductConditionStatus.AddQuantity,
            _ when Comparison == ComboQuantityComparison.Exact && actual > target => ComboProductConditionStatus.ReduceQuantity,
            _ => ComboProductConditionStatus.Met
        };
        return new ComboProductProgress(ProductId, IsRequired, Comparison, target, actual, status);
    }
}

public sealed record ComboProductProgress(
    Guid ProductId, bool IsRequired, ComboQuantityComparison Comparison,
    int TargetQuantity, long ActualQuantity, ComboProductConditionStatus Status);

public sealed record ComboQualification(
    int QualifiedCount, int MinimumDistinctProducts, int? MaximumDistinctProducts,
    bool AboveMaximum, bool RequiredMet, bool IsEligible, IReadOnlyList<ComboProductProgress> Products);
