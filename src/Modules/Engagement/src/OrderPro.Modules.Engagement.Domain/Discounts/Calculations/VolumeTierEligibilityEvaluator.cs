using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class VolumeTierEligibilityEvaluator
{
    public static VolumeTierEligibility Evaluate(
        Guid discountId,
        DiscountTier tier,
        IReadOnlyList<DiscountLine> scope,
        decimal minimumCartAmount = 0,
        long scopedCartAmount = 0,
        bool generalConditionsSatisfied = true)
    {
        if (tier.Products.Count == 0)
        {
            return Empty(discountId, tier, "TierHasNoProducts");
        }

        Dictionary<Guid, AggregatedTierProduct> purchases =
            TierProductConditionEvaluator.Aggregate([.. tier.Products], scope);
        IReadOnlyList<TierProductEvaluation> products =
            TierProductConditionEvaluator.Evaluate([.. tier.Products], purchases);
        Guid[] present = [.. products.Where(item => item.ActualQuantity > 0).Select(item => item.ProductId)];
        Guid[] qualified = [.. products.Where(item => item.Status == TierProductStatus.Qualified).Select(item => item.ProductId)];
        Guid[] qualifiedLines =
        [
            .. products
                .Where(item => item.Status == TierProductStatus.Qualified)
                .SelectMany(item => item.LineIds)
        ];
        bool requiredSatisfied = products
            .Where(item => item.IsRequired)
            .All(item => item.Status == TierProductStatus.Qualified);
        bool hasQualified = qualified.Length > 0;
        TierPurchaseMetrics metrics = TierPurchaseMetricsCalculator.Measure(
            products,
            purchases,
            tier.HasCartonCondition);
        bool packagingUnavailable = tier.HasCartonCondition && !metrics.PackagingValid;
        TierRangeCondition quantity = TierRangeEvaluator.Evaluate(metrics.TotalQuantity, tier.MinQuantity, tier.MaxQuantity);
        TierRangeCondition cartons = TierRangeEvaluator.EvaluateCarton(
            metrics.CartonNumerator,
            metrics.CartonDenominator,
            tier.MinCartons,
            tier.MaxCartons,
            !packagingUnavailable);
        TierRangeCondition amount = TierRangeEvaluator.Evaluate(metrics.TotalAmount, tier.MinAmount, tier.MaxAmount);
        TierRangeCondition distinct = TierRangeEvaluator.Evaluate(
            metrics.DistinctProductCount,
            tier.MinDistinctProducts,
            tier.MaxDistinctProducts);
        bool cartAmountRequired = minimumCartAmount > 0;
        TierRangeCondition cartAmount = cartAmountRequired
            ? TierRangeEvaluator.Evaluate(scopedCartAmount, (long)decimal.Truncate(minimumCartAmount), null)
            : new TierRangeCondition(null, null, scopedCartAmount, 0, 0, TierConditionStatus.NotConfigured);

        var reasons = new List<string>();
        if (!generalConditionsSatisfied)
        {
            reasons.Add("GeneralConditionsNotMet");
        }

        foreach (TierProductEvaluation product in products.Where(item => item.IsRequired))
        {
            if (product.Status == TierProductStatus.Absent)
            {
                reasons.Add("RequiredProductMissing");
            }
            else if (product.Status == TierProductStatus.BelowMinimum)
            {
                reasons.Add("RequiredProductBelowMinimum");
            }
            else if (product.Status == TierProductStatus.AboveMaximum)
            {
                reasons.Add("RequiredProductAboveMaximum");
            }
            else if (product.Status is TierProductStatus.Unavailable or TierProductStatus.InvalidConfiguration)
            {
                reasons.Add(product.Status == TierProductStatus.Unavailable ? "ProductUnavailable" : "InvalidConfiguration");
            }
        }

        if (!hasQualified)
        {
            reasons.Add("NoEligibleLines");
        }

        AddRangeReason(reasons, quantity, "QuantityBelowMinimum", "QuantityAboveMaximum");
        if (packagingUnavailable)
        {
            reasons.Add("InvalidPackaging");
        }
        else
        {
            AddRangeReason(reasons, cartons, "CartonsBelowMinimum", "CartonsAboveMaximum");
        }

        AddRangeReason(reasons, amount, "AmountBelowMinimum", "AmountAboveMaximum");
        AddRangeReason(reasons, distinct, "DistinctProductsBelowMinimum", "DistinctProductsAboveMaximum");
        if (cartAmountRequired && !cartAmount.IsSatisfied)
        {
            reasons.Add("MinimumCartAmountNotMet");
        }

        bool eligible = generalConditionsSatisfied
            && hasQualified
            && requiredSatisfied
            && quantity.IsSatisfied
            && cartons.IsSatisfied
            && amount.IsSatisfied
            && distinct.IsSatisfied
            && cartAmount.IsSatisfied
            && !packagingUnavailable;
        if (eligible)
        {
            reasons.Clear();
            reasons.Add("Eligible");
        }

        Guid[] rewardLines = ResolveRewardLines(tier, products, present);
        return new VolumeTierEligibility(
            discountId,
            tier.Id,
            tier.TierOrder,
            products,
            present,
            qualified,
            qualifiedLines,
            rewardLines,
            requiredSatisfied,
            quantity,
            cartons,
            amount,
            distinct,
            cartAmount,
            eligible,
            false,
            reasons,
            tier.RewardKind,
            RewardValue(tier),
            tier.RewardScope,
            metrics.TotalQuantity,
            metrics.DisplayCartons,
            metrics.TotalAmount,
            metrics.DistinctProductCount);
    }

    private static Guid[] ResolveRewardLines(
        DiscountTier tier,
        IReadOnlyList<TierProductEvaluation> products,
        IReadOnlyList<Guid> present)
    {
        HashSet<Guid> rewardProducts = tier.RewardScope == VolumeRewardScope.AllPresentTierProducts
            ? [.. present]
            : [.. products.Where(item => item.Status == TierProductStatus.Qualified).Select(item => item.ProductId)];
        return
        [
            .. products
                .Where(item => rewardProducts.Contains(item.ProductId))
                .SelectMany(item => item.LineIds)
        ];
    }

    private static void AddRangeReason(
        List<string> reasons,
        TierRangeCondition condition,
        string below,
        string above)
    {
        if (condition.Status == TierConditionStatus.BelowMinimum)
        {
            reasons.Add(below);
        }
        else if (condition.Status == TierConditionStatus.AboveMaximum)
        {
            reasons.Add(above);
        }
    }

    private static VolumeTierEligibility Empty(Guid discountId, DiscountTier tier, string reason) =>
        new(
            discountId,
            tier.Id,
            tier.TierOrder,
            [],
            [],
            [],
            [],
            [],
            false,
            new TierRangeCondition(tier.MinQuantity, tier.MaxQuantity, 0, 0, 0, TierConditionStatus.Unavailable),
            new TierRangeCondition(tier.MinCartons, tier.MaxCartons, 0, 0, 0, TierConditionStatus.Unavailable),
            new TierRangeCondition(tier.MinAmount, tier.MaxAmount, 0, 0, 0, TierConditionStatus.Unavailable),
            new TierRangeCondition(tier.MinDistinctProducts, tier.MaxDistinctProducts, 0, 0, 0, TierConditionStatus.Unavailable),
            new TierRangeCondition(null, null, 0, 0, 0, TierConditionStatus.NotConfigured),
            false,
            false,
            [reason],
            tier.RewardKind,
            RewardValue(tier),
            tier.RewardScope,
            0,
            0,
            0,
            0);

    private static decimal? RewardValue(DiscountTier tier) => tier.RewardKind switch
    {
        VolumeTierRewardKind.Percent => tier.Percent,
        VolumeTierRewardKind.FixedAmount => tier.FixedAmount,
        _ => null
    };
}
