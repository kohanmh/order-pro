using System.Numerics;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountProgressPolicy
{
    private static readonly HashSet<Guid> EmptyCategories = [];

    /// <summary>
    /// Piece-volume product-schemes count every cart line in the scheme product set
    /// (same idea as cart pricing). Carton schemes use
    /// <see cref="ProductSchemesCartonProgress"/> when packaging facts are present.
    /// Missing or mismatched quantity arrays keep the legacy single-product count.
    /// </summary>
    public static int ProductSchemesVolumeQuantity(
        DiscountCandidate candidate,
        Guid focusProductId,
        IReadOnlySet<Guid> focusCategoryIds,
        int focusQuantity,
        IReadOnlyList<Guid> cartProductIds,
        IReadOnlyList<int> cartProductQuantities)
    {
        int focus = Math.Max(0, focusQuantity);
        if (candidate.Scheme.Category != DiscountCategory.Volume
            || VolumeQuantityPolicy.IsCarton(candidate.Scheme)
            || cartProductIds.Count == 0
            || cartProductIds.Count != cartProductQuantities.Count)
        {
            return focus;
        }

        int sum = 0;
        bool includedFocus = false;
        for (int index = 0; index < cartProductIds.Count; index++)
        {
            Guid productId = cartProductIds[index];
            int quantity = Math.Max(0, cartProductQuantities[index]);
            IReadOnlySet<Guid> categories = EmptyCategories;
            if (productId == focusProductId)
            {
                quantity = focus;
                categories = focusCategoryIds;
                includedFocus = true;
            }

            if (!CountsTowardProductSchemesVolume(candidate, productId, categories))
            {
                continue;
            }

            sum = checked(sum + quantity);
        }

        if (!includedFocus
            && CountsTowardProductSchemesVolume(candidate, focusProductId, focusCategoryIds))
        {
            sum = checked(sum + focus);
        }

        return sum;
    }

    /// <summary>
    /// Carton-volume progress across eligible cart lines when each line has packaging.
    /// Tier unlock uses shared carton share; remaining copy for PDP is focus-product
    /// pieces with unit "عدد" (not milli-cartons / "کارتن").
    /// Returns null to keep the legacy focus-product Calculate path.
    /// </summary>
    public static LadderProgress? ProductSchemesCartonProgress(
        DiscountCandidate candidate,
        Guid focusProductId,
        IReadOnlySet<Guid> focusCategoryIds,
        int focusQuantity,
        int focusPiecesPerCarton,
        IReadOnlyList<Guid> cartProductIds,
        IReadOnlyList<int> cartProductQuantities,
        IReadOnlyList<int> cartProductPiecesPerCarton,
        long cartSubtotalMinorUnits)
    {
        if (candidate.Scheme.Category != DiscountCategory.Volume
            || !VolumeQuantityPolicy.IsCarton(candidate.Scheme)
            || cartProductIds.Count == 0
            || cartProductIds.Count != cartProductQuantities.Count
            || cartProductIds.Count != cartProductPiecesPerCarton.Count)
        {
            return null;
        }

        var shares = new List<(int Quantity, int PiecesPerCarton)>(cartProductIds.Count);
        bool includedFocus = false;
        for (int index = 0; index < cartProductIds.Count; index++)
        {
            Guid productId = cartProductIds[index];
            int quantity = Math.Max(0, cartProductQuantities[index]);
            int piecesPerCarton = Math.Max(0, cartProductPiecesPerCarton[index]);
            IReadOnlySet<Guid> categories = EmptyCategories;
            if (productId == focusProductId)
            {
                quantity = Math.Max(0, focusQuantity);
                piecesPerCarton = Math.Max(0, focusPiecesPerCarton);
                categories = focusCategoryIds;
                includedFocus = true;
            }

            if (piecesPerCarton <= 0
                || !CountsTowardProductSchemesVolume(candidate, productId, categories))
            {
                continue;
            }

            shares.Add((quantity, piecesPerCarton));
        }

        if (!includedFocus
            && Math.Max(0, focusPiecesPerCarton) > 0
            && CountsTowardProductSchemesVolume(candidate, focusProductId, focusCategoryIds))
        {
            shares.Add((Math.Max(0, focusQuantity), Math.Max(0, focusPiecesPerCarton)));
        }

        if (shares.Count == 0)
        {
            return null;
        }

        (BigInteger numerator, BigInteger denominator) =
            PositiveFractionMath.Sum(shares.Select(share => (share.Quantity, share.PiecesPerCarton)));
        LadderProgress? aggregate = LadderProgressPolicy.CalculateCartonAggregate(
            candidate.Scheme,
            candidate.Tiers,
            numerator,
            denominator,
            Math.Max(0, cartSubtotalMinorUnits));
        return aggregate is null
            ? null
            : ToProductSchemesCartonPieceDisplay(
                aggregate,
                focusPiecesPerCarton,
                numerator,
                denominator);
    }

    /// <summary>
    /// Maps carton-share progress to focus-SKU piece counts for PDP copy.
    /// Remaining uses exact fraction math (same contract as cart suggestions) so
    /// milli RoundScaled + ceil cannot inflate pieces (e.g. 1/12 → 11, not 12).
    /// </summary>
    private static LadderProgress ToProductSchemesCartonPieceDisplay(
        LadderProgress aggregate,
        int focusPiecesPerCarton,
        BigInteger shareNumerator,
        BigInteger shareDenominator)
    {
        int piecesPerCarton = Math.Max(0, focusPiecesPerCarton);
        if (piecesPerCarton <= 0
            || shareDenominator <= 0
            || !string.Equals(
                aggregate.Metric,
                DiscountProgressMetrics.CartonShare,
                StringComparison.Ordinal))
        {
            return aggregate;
        }

        long countedPieces = (long)(shareNumerator * piecesPerCarton / shareDenominator);
        long? targetPieces = null;
        long remainingPieces = 0;
        if (aggregate.TargetQuantity is long targetMilli && targetMilli > 0)
        {
            decimal nextMinimum = targetMilli / 1000m;
            targetPieces = PositiveFractionMath.UnitsToReachMinimum(
                BigInteger.Zero,
                BigInteger.One,
                nextMinimum,
                piecesPerCarton) ?? 0;
            if (aggregate.RemainingQuantity > 0)
            {
                remainingPieces = PositiveFractionMath.UnitsToReachMinimum(
                    shareNumerator,
                    shareDenominator,
                    nextMinimum,
                    piecesPerCarton) ?? 0;
            }
        }

        return aggregate with
        {
            Metric = DiscountProgressMetrics.Quantity,
            UnitLabel = "عدد",
            CountedQuantity = countedPieces,
            TargetQuantity = targetPieces,
            RemainingQuantity = remainingPieces
        };
    }

    /// <summary>
    /// Product-list volume schemes: membership in ProductIds is enough. Sibling cart
    /// lines on product-schemes do not carry category facts, so requiring category
    /// overlap would drop them and leave progress stuck on the focus SKU only.
    /// </summary>
    private static bool CountsTowardProductSchemesVolume(
        DiscountCandidate candidate,
        Guid productId,
        IReadOnlySet<Guid> categoryIds) =>
        candidate.ProductIds.Count > 0
            ? candidate.ProductIds.Contains(productId)
            : DiscountProductScopePolicy.Matches(candidate, productId, categoryIds);

    public static LadderProgress? Calculate(
        DiscountCandidate candidate,
        int productQuantity,
        int piecesPerCarton,
        long cartSubtotalMinorUnits,
        IReadOnlySet<Guid> cartProductIds) =>
        candidate.Scheme.Category switch
        {
            DiscountCategory.Volume => LadderProgressPolicy.Calculate(
                candidate.Scheme,
                candidate.Tiers,
                productQuantity,
                piecesPerCarton,
                cartSubtotalMinorUnits),
            DiscountCategory.Cart => Cart(candidate.Scheme, cartSubtotalMinorUnits),
            DiscountCategory.Combo when candidate.Scheme.ComboRules is null =>
                Combo(candidate.Scheme, candidate.ProductIds, cartProductIds),
            _ => null
        };

    private static LadderProgress Cart(Discount discount, long subtotal)
    {
        long current = Math.Max(0, subtotal);
        long target = decimal.ToInt64(decimal.Ceiling(Math.Max(0, discount.MinimumCartAmount)));
        string reward = Reward(discount);
        if (target == 0)
        {
            return new LadderProgress(false, true, DiscountProgressMetrics.None, current, "ریال", null, reward, 0, 100, reward);
        }

        bool active = current >= target;
        long remaining = Math.Max(0, target - current);
        return new LadderProgress(
            true,
            active,
            DiscountProgressMetrics.Amount,
            current,
            "ریال",
            target,
            reward,
            remaining,
            active ? 100 : Percent(current, target),
            active ? reward : string.Empty);
    }

    private static LadderProgress Combo(
        Discount discount,
        IReadOnlySet<Guid> requiredProductIds,
        IReadOnlySet<Guid> cartProductIds)
    {
        string reward = Reward(discount);
        if (requiredProductIds.Count == 0)
        {
            return new LadderProgress(false, true, DiscountProgressMetrics.None, 0, "کالا", null, reward, 0, 100, reward);
        }

        int current = requiredProductIds.Count(cartProductIds.Contains);
        int target = requiredProductIds.Count;
        bool active = current >= target;
        return new LadderProgress(
            true,
            active,
            DiscountProgressMetrics.Items,
            current,
            "کالا",
            target,
            reward,
            Math.Max(0, target - current),
            active ? 100 : Percent(current, target),
            active ? reward : string.Empty);
    }

    private static int Percent(long current, long target) =>
        target <= 0
            ? 100
            : Math.Min(99, (int)decimal.Floor(Math.Max(0, current) * 100m / target));

    private static string Reward(Discount discount) =>
        $"{discount.Value:0.##}{(discount.ValueKind == PromotionValueKind.Percent ? "٪" : " ریال")}";
}
