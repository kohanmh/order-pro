using System.Numerics;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record LadderProgress(
    bool ShowProgress,
    bool IsActive,
    string Metric,
    long CountedQuantity,
    string UnitLabel,
    long? TargetQuantity,
    string TargetLabel,
    long RemainingQuantity,
    int ProgressPercent,
    string ActiveLabel,
    /// <summary>Next-tier reward text (e.g. "۸٪"); empty when there is no further step.</summary>
    string TargetReward = "");

public static class DiscountProgressMetrics
{
    public const string None = "none";
    public const string Quantity = "quantity";
    public const string Amount = "amount";
    public const string Items = "items";
    /// <summary>Counted/target are milli-cartons (1000 = 1.000 carton) for aggregate carton schemes.</summary>
    public const string CartonShare = "carton_share";
}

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
            : DiscountEngine.MatchesProductOrVolumeTarget(candidate, productId, categoryIds);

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

public static class LadderProgressPolicy
{
    public static LadderProgress? Calculate(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        int cartPieces,
        int piecesPerCarton,
        long eligibleAmountMinorUnits = 0)
    {
        if (discount.Category != DiscountCategory.Volume)
        {
            return null;
        }

        if (VolumeQuantityPolicy.IsCarton(discount))
        {
            return CalculateCarton(discount, tiers, cartPieces, piecesPerCarton, eligibleAmountMinorUnits);
        }

        int counted = cartPieces;
        string unit = VolumeQuantityPolicy.PersianUnit(discount);
        if (tiers.Count == 0)
        {
            if (discount.MinimumQuantity <= 0)
            {
                string reward = Reward(discount, discount.Value);
                return new LadderProgress(false, true, DiscountProgressMetrics.None, counted, unit, null, reward, 0, 100, reward);
            }

            bool active = counted >= discount.MinimumQuantity;
            int flatRemaining = Math.Max(0, discount.MinimumQuantity - counted);
            return new LadderProgress(
                true,
                active,
                DiscountProgressMetrics.Quantity,
                counted,
                unit,
                discount.MinimumQuantity,
                Reward(discount, discount.Value),
                flatRemaining,
                active ? 100 : Math.Min(99, counted * 100 / discount.MinimumQuantity),
                active ? Reward(discount, discount.Value) : string.Empty);
        }

        DiscountTier[] ordered = tiers.OrderBy(x => x.MinQuantity).ThenBy(x => x.Id).ToArray();
        DiscountTier? activeTier = VolumeQuantityPolicy.SelectTierFor(
            discount, ordered, counted, piecesPerCarton, eligibleAmountMinorUnits);
        DiscountTier? target = ordered.FirstOrDefault(x => x.MinQuantity > counted
            || x.MinAmount > eligibleAmountMinorUnits);
        if (target is null)
        {
            return new LadderProgress(
                true,
                activeTier is not null,
                DiscountProgressMetrics.Quantity,
                counted,
                unit,
                (int?)activeTier?.MinQuantity,
                string.Empty,
                0,
                100,
                activeTier is null ? string.Empty : Reward(discount, activeTier.Value));
        }

        int remaining = (int)Math.Max(0, (target.MinQuantity ?? 0) - counted);
        string targetReward = Reward(discount, target.Value);
        return new LadderProgress(
            true,
            activeTier is not null,
            DiscountProgressMetrics.Quantity,
            counted,
            unit,
            (int?)target.MinQuantity,
            targetReward,
            remaining,
            target.MinQuantity is decimal targetMinimum && counted >= targetMinimum
                ? 100
                : (int)Math.Min(99, counted * 100 / Math.Max(1, target.MinQuantity ?? 1)),
            activeTier is null ? string.Empty : Reward(discount, activeTier.Value),
            targetReward);
    }

    /// <summary>
    /// Carton progress for one product, expressed in orderable pieces: the counted and
    /// target quantities are pieces, and the target label shows the decimal carton bound.
    /// Unknown packaging cannot be measured, so no progress is shown for that product.
    /// </summary>
    private static LadderProgress? CalculateCarton(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        int cartPieces,
        int piecesPerCarton,
        long eligibleAmountMinorUnits)
    {
        int counted = Math.Max(0, cartPieces);
        if (piecesPerCarton <= 0)
        {
            return new LadderProgress(false, false, DiscountProgressMetrics.Quantity, counted, "عدد", null, string.Empty, 0, 0, string.Empty);
        }

        if (tiers.Count == 0)
        {
            string reward = Reward(discount, discount.Value);
            if (discount.MinimumQuantity <= 0)
            {
                return new LadderProgress(false, true, DiscountProgressMetrics.None, counted, "عدد", null, reward, 0, 100, reward);
            }

            long targetPieces = (long)discount.MinimumQuantity * piecesPerCarton;
            bool flatActive = VolumeQuantityPolicy.MeetsSchemeMinimum(discount, counted, piecesPerCarton);
            long flatRemaining = Math.Max(0, targetPieces - counted);
            int flatPercent = targetPieces <= 0
                ? 100
                : (int)Math.Min(99, counted * 100L / targetPieces);
            return new LadderProgress(
                true,
                flatActive,
                DiscountProgressMetrics.Quantity,
                counted,
                "عدد",
                targetPieces > int.MaxValue ? null : targetPieces,
                $"{discount.MinimumQuantity} {VolumeQuantityPolicy.PersianUnit(discount)}",
                flatRemaining > int.MaxValue ? int.MaxValue : flatRemaining,
                flatActive ? 100 : flatPercent,
                flatActive ? reward : string.Empty);
        }

        DiscountTier? activeTier = VolumeQuantityPolicy.SelectTierFor(
            discount, tiers, counted, piecesPerCarton, eligibleAmountMinorUnits);
        (DiscountTier Tier, int Pieces)[] reachable = tiers
            .Select(tier => (Tier: tier, Pieces: VolumeQuantityPolicy.FirstPiecesForTierMinimum(discount, tier, piecesPerCarton)))
            .Where(x => x.Pieces is > 0
                && x.Tier.QualifiesCarton(x.Pieces.GetValueOrDefault(), piecesPerCarton,
                    Math.Max(eligibleAmountMinorUnits, x.Tier.MinAmount)))
            .Select(x => (x.Tier, Pieces: x.Pieces.GetValueOrDefault()))
            .OrderBy(x => x.Pieces)
            .ThenBy(x => x.Tier.Id)
            .ToArray();
        (DiscountTier Tier, int Pieces) target = reachable.FirstOrDefault(x => x.Pieces > counted);
        string activeLabel = activeTier is null ? string.Empty : Reward(discount, activeTier.Value);
        if (target.Tier is null)
        {
            return new LadderProgress(
                true,
                activeTier is not null,
                DiscountProgressMetrics.Quantity,
                counted,
                "عدد",
                null,
                string.Empty,
                0,
                100,
                activeLabel);
        }

        int targetPiecesValue = target.Pieces;
        int remaining = Math.Max(0, targetPiecesValue - counted);
        decimal min = target.Tier.MinQuantity ?? 0;
        string targetReward = Reward(discount, target.Tier.Value);
        return new LadderProgress(
            true,
            activeTier is not null,
            DiscountProgressMetrics.Quantity,
            counted,
            "عدد",
            targetPiecesValue,
            $"از {min} {VolumeQuantityPolicy.PersianUnit(discount)}",
            remaining,
            Math.Min(99, (int)(counted * 100L / targetPiecesValue)),
            activeLabel,
            targetReward);
    }

    private static string Reward(Discount discount, decimal value) =>
        $"{value:0.##}{(discount.ValueKind == PromotionValueKind.Percent ? "٪" : " ریال")}";

    /// <summary>
    /// Shared carton-volume progress (percent or fixed) for every eligible product
    /// in one cart scope. Counted/target use milli-cartons so 0.33 of 1.00 carton
    /// renders without inventing pieces.
    /// </summary>
    public static LadderProgress? CalculateCartonAggregate(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        BigInteger shareNumerator,
        BigInteger shareDenominator,
        long eligibleAmountMinorUnits)
    {
        if (!VolumeQuantityPolicy.IsCarton(discount) || shareDenominator <= 0)
        {
            return new LadderProgress(
                false,
                false,
                DiscountProgressMetrics.CartonShare,
                0,
                VolumeQuantityPolicy.PersianUnit(discount),
                null,
                string.Empty,
                0,
                0,
                string.Empty);
        }

        long countedMilli = (long)PositiveFractionMath.RoundScaled(shareNumerator, shareDenominator, 1000);
        if (tiers.Count == 0)
        {
            string reward = Reward(discount, discount.Value);
            if (discount.MinimumQuantity <= 0)
            {
                return new LadderProgress(
                    false,
                    true,
                    DiscountProgressMetrics.None,
                    countedMilli,
                    VolumeQuantityPolicy.PersianUnit(discount),
                    null,
                    reward,
                    0,
                    100,
                    reward);
            }

            bool flatActive = VolumeQuantityPolicy.MeetsSchemeMinimumShare(
                discount,
                shareNumerator,
                shareDenominator);
            long targetMilli = (long)decimal.Round(discount.MinimumQuantity * 1000m, 0, MidpointRounding.AwayFromZero);
            return new LadderProgress(
                true,
                flatActive,
                DiscountProgressMetrics.CartonShare,
                countedMilli,
                VolumeQuantityPolicy.PersianUnit(discount),
                targetMilli,
                $"{discount.MinimumQuantity} {VolumeQuantityPolicy.PersianUnit(discount)}",
                flatActive ? 0 : Math.Max(1, targetMilli - countedMilli),
                flatActive ? 100 : CartonProgressPercent(shareNumerator, shareDenominator, discount.MinimumQuantity),
                flatActive ? reward : string.Empty);
        }

        DiscountTier? activeTier = VolumeQuantityPolicy.SelectTierForCartonShare(
            discount,
            tiers,
            shareNumerator,
            shareDenominator,
            eligibleAmountMinorUnits);
        DiscountTier? next = tiers
            .Where(tier =>
                !tier.QualifiesCartonShare(shareNumerator, shareDenominator, eligibleAmountMinorUnits)
                && tier.MinQuantity is > 0
                && (tier.MaxQuantity is not decimal maximum
                    || PositiveFractionMath.Compare(shareNumerator, shareDenominator, maximum) <= 0)
                && (tier.MaxAmount == 0 || eligibleAmountMinorUnits <= tier.MaxAmount))
            .OrderBy(tier => tier.EffectiveMinimum)
            .ThenBy(tier => tier.Id)
            .FirstOrDefault();
        string activeLabel = activeTier is null ? string.Empty : Reward(discount, activeTier.Value);
        if (next is null)
        {
            return new LadderProgress(
                true,
                activeTier is not null,
                DiscountProgressMetrics.CartonShare,
                countedMilli,
                VolumeQuantityPolicy.PersianUnit(discount),
                null,
                string.Empty,
                0,
                activeTier is null ? 0 : 100,
                activeLabel);
        }

        decimal nextMinimum = next.EffectiveMinimum;
        long nextMilli = (long)decimal.Round(
            nextMinimum * 1000m,
            0,
            MidpointRounding.AwayFromZero);
        string targetReward = Reward(discount, next.Value);
        return new LadderProgress(
            true,
            activeTier is not null,
            DiscountProgressMetrics.CartonShare,
            countedMilli,
            VolumeQuantityPolicy.PersianUnit(discount),
            nextMilli,
            $"از {next.MinQuantity} {VolumeQuantityPolicy.PersianUnit(discount)}",
            PositiveFractionMath.Compare(shareNumerator, shareDenominator, nextMinimum) < 0
                ? Math.Max(1, nextMilli - countedMilli)
                : 0,
            CartonProgressPercent(shareNumerator, shareDenominator, nextMinimum),
            activeLabel,
            targetReward);
    }

    private static int CartonProgressPercent(BigInteger numerator, BigInteger denominator, decimal target)
    {
        (BigInteger targetNumerator, BigInteger targetDenominator) = PositiveFractionMath.FromDecimal(target);
        BigInteger percent = numerator * targetDenominator * 100 / (denominator * targetNumerator);
        return (int)BigInteger.Min(99, percent);
    }
}

public sealed record ProductPricePreview(
    bool HasDiscount,
    long OriginalPriceMinorUnits,
    long FinalPriceMinorUnits,
    long DiscountAmountMinorUnits,
    decimal DiscountPercent,
    int Quantity,
    bool HasTimedDiscount,
    DateTime? ExpiresAtUtc,
    IReadOnlyList<string> AppliedDiscountNames,
    int SuggestedQuantity = 0,
    long LineDiscountAmountMinorUnits = 0,
    decimal MaxMarginPercent = 0);

public static class ProductPricePreviewPolicy
{
    public static Result<ProductPricePreview> Preview(
        Guid productId,
        long unitPriceMinorUnits,
        int quantity,
        int piecesPerCarton,
        IReadOnlySet<Guid> categoryIds,
        DiscountAudience audience,
        IReadOnlyList<DiscountCandidate> candidates,
        DateTime atUtc,
        Guid? vendorId = null)
    {
        if (productId == Guid.Empty || unitPriceMinorUnits < 0 || quantity <= 0)
        {
            return Result.Failure<ProductPricePreview>(DiscountErrors.InvalidPreview);
        }

        Guid? vendor = vendorId is { } id && id != Guid.Empty ? id : null;
        var line = new DiscountLine(productId, productId, vendor, quantity, unitPriceMinorUnits, piecesPerCarton, categoryIds);
        Result<DiscountEvaluation> result = DiscountEngine.Evaluate([line], audience, candidates, atUtc);
        if (result.IsFailure)
        {
            return Result.Failure<ProductPricePreview>(result.Error);
        }

        long final = UnitPrice(result.Value.TotalMinorUnits, quantity);
        int suggestedQuantity = quantity;
        decimal suggestedMarginPercent = 0m;
        DiscountCandidate[] volumeCandidates =
            [.. candidates.Where(x => MatchesVolumeProduct(x, productId, categoryIds, vendor))];
        int volumeQuantity = VolumePreviewQuantity(
            quantity,
            unitPriceMinorUnits,
            piecesPerCarton,
            volumeCandidates);
        if (volumeQuantity > quantity && volumeCandidates.Length > 0)
        {
            Result<DiscountEvaluation> volume = DiscountEngine.Evaluate(
                [line with { Quantity = volumeQuantity }],
                audience,
                volumeCandidates,
                atUtc);
            if (volume.IsFailure)
            {
                return Result.Failure<ProductPricePreview>(volume.Error);
            }

            long volumeUnit = UnitPrice(volume.Value.TotalMinorUnits, volumeQuantity);
            if (volume.Value.DiscountMinorUnits > 0 && volumeUnit < final)
            {
                suggestedQuantity = volumeQuantity;
                suggestedMarginPercent = decimal.Round(
                    (unitPriceMinorUnits - volumeUnit) * 100m / unitPriceMinorUnits,
                    2,
                    MidpointRounding.AwayFromZero);
            }
        }

        DiscountCandidate[] comboCandidates =
            [.. candidates.Where(x => MatchesComboProduct(
                x,
                productId,
                categoryIds,
                audience,
                vendor,
                atUtc))];
        foreach (IGrouping<int, DiscountCandidate> group in comboCandidates
            .Where(candidate => candidate.Scheme.ComboRules is null)
            .Select(candidate => new
            {
                Candidate = candidate,
                RequiredQuantity = candidate.ProductQuantities?.GetValueOrDefault(productId) ?? 0
            })
            .Where(item => item.RequiredQuantity > quantity)
            .GroupBy(item => item.RequiredQuantity, item => item.Candidate)
            .OrderBy(group => group.Key))
        {
            decimal comboMargin = group.Max(candidate => PotentialMarginPercent(
                candidate.Scheme,
                unitPriceMinorUnits,
                group.Key));
            if (suggestedQuantity <= quantity
                || comboMargin > suggestedMarginPercent
                || comboMargin == suggestedMarginPercent && group.Key < suggestedQuantity)
            {
                suggestedQuantity = group.Key;
            }

            suggestedMarginPercent = Math.Max(suggestedMarginPercent, comboMargin);
        }

        long discount = unitPriceMinorUnits - final;
        decimal percent = unitPriceMinorUnits == 0
            ? 0
            : decimal.Round(discount * 100m / unitPriceMinorUnits, 2, MidpointRounding.AwayFromZero);
        var appliedIds = result.Value.Applied.Select(x => x.DiscountId).ToHashSet();
        DiscountCandidate[] appliedCandidates =
            [.. candidates.Where(x => appliedIds.Contains(x.Scheme.Id))];
        Discount[] applied = appliedCandidates.Select(x => x.Scheme).ToArray();
        DateTime[] expiries = applied.Where(x => x.EndsAtUtc.HasValue).Select(x => x.EndsAtUtc!.Value).ToArray();
        // Badge ceiling = max percent across matching schemes/tiers (not the active tier only).
        DiscountCandidate[] ceilingCandidates =
        [
            .. appliedCandidates
                .Concat(volumeCandidates)
                .Concat(comboCandidates)
                .GroupBy(candidate => candidate.Scheme.Id)
                .Select(group => group.First())
        ];
        decimal maxMargin = Math.Max(
            SchemeCeilingMarginPercent(ceilingCandidates, percent),
            suggestedMarginPercent);
        return new ProductPricePreview(
            result.Value.DiscountMinorUnits > 0,
            unitPriceMinorUnits,
            final,
            discount,
            percent,
            quantity,
            expiries.Length > 0,
            expiries.Length == 0 ? null : expiries.Min(),
            applied.Select(x => x.Name).ToArray(),
            suggestedQuantity,
            result.Value.DiscountMinorUnits,
            maxMargin);
    }

    /// <summary>
    /// Storefront maxMarginPercent: highest percent value on matching schemes
    /// (volume = max tier value; otherwise scheme.Value). Independent of current qty tier.
    /// </summary>
    private static decimal SchemeCeilingMarginPercent(
        IReadOnlyList<DiscountCandidate> candidates,
        decimal effectivePercent)
    {
        decimal max = 0m;
        foreach (DiscountCandidate candidate in candidates)
        {
            Discount scheme = candidate.Scheme;
            if (scheme.ValueKind != PromotionValueKind.Percent)
            {
                continue;
            }

            if (scheme.Category == DiscountCategory.Volume && candidate.Tiers.Count > 0)
            {
                max = Math.Max(max, candidate.Tiers.Max(tier => Math.Min(100m, tier.Value)));
                continue;
            }

            max = Math.Max(max, Math.Min(100m, scheme.Value));
        }

        if (max <= 0 && effectivePercent > 0)
        {
            max = Math.Min(100m, effectivePercent);
        }

        return decimal.Round(max, 2, MidpointRounding.AwayFromZero);
    }

    private static bool MatchesVolumeProduct(
        DiscountCandidate candidate,
        Guid productId,
        IReadOnlySet<Guid> categoryIds,
        Guid? vendorId) =>
        candidate.Scheme.Category == DiscountCategory.Volume
        && DiscountEngine.MatchesProductOrVolumeTarget(candidate, productId, categoryIds)
        && (candidate.VendorIds.Count == 0
            || vendorId.HasValue && candidate.VendorIds.Contains(vendorId.Value));

    private static bool MatchesComboProduct(
        DiscountCandidate candidate,
        Guid productId,
        IReadOnlySet<Guid> categoryIds,
        DiscountAudience audience,
        Guid? vendorId,
        DateTime atUtc) =>
        candidate.Scheme.Category == DiscountCategory.Combo
        && candidate.ProductIds.Contains(productId)
        && (candidate.CategoryIds.Count == 0 || categoryIds.Overlaps(candidate.CategoryIds))
        && candidate.Scheme.IsRunning(atUtc)
        && DiscountEngine.AudienceMatches(candidate, audience)
        && (candidate.VendorIds.Count == 0
            || vendorId.HasValue && candidate.VendorIds.Contains(vendorId.Value));

    private static decimal PotentialMarginPercent(
        Discount discount,
        long unitPriceMinorUnits,
        int targetQuantity)
    {
        if (discount.ValueKind == PromotionValueKind.Percent)
        {
            return Math.Clamp(discount.Value, 0m, 100m);
        }

        long subtotal = checked(unitPriceMinorUnits * targetQuantity);
        if (subtotal <= 0)
        {
            return 0m;
        }

        decimal amount = discount.MaximumDiscountAmount > 0
            ? Math.Min(discount.Value, discount.MaximumDiscountAmount)
            : discount.Value;
        return decimal.Round(
            Math.Clamp(amount * 100m / subtotal, 0m, 100m),
            2,
            MidpointRounding.AwayFromZero);
    }

    private static int VolumePreviewQuantity(
        int quantity,
        long unitPriceMinorUnits,
        int piecesPerCarton,
        IReadOnlyList<DiscountCandidate> volumeCandidates)
    {
        int needed = quantity;
        foreach (DiscountCandidate candidate in volumeCandidates)
        {
            Discount discount = candidate.Scheme;
            if (candidate.Tiers.Count == 0)
            {
                needed = Math.Max(needed, RequiredSchemePieces(discount, piecesPerCarton));
                continue;
            }

            foreach (DiscountTier tier in candidate.Tiers
                .OrderBy(x => x.EffectiveMinimum)
                .ThenBy(x => x.MinAmount)
                .ThenBy(x => x.Id))
            {
                int? pieces = PiecesToQualify(discount, tier, quantity, unitPriceMinorUnits, piecesPerCarton);
                if (pieces is > 0)
                {
                    needed = Math.Max(needed, pieces.Value);
                    break;
                }
            }
        }

        return Math.Max(1, needed);
    }

    private static int? PiecesToQualify(
        Discount discount,
        DiscountTier tier,
        int currentPieces,
        long unitPriceMinorUnits,
        int piecesPerCarton)
    {
        int? minimum = VolumeQuantityPolicy.FirstPiecesForTierMinimum(discount, tier, piecesPerCarton);
        if (minimum is null)
        {
            return null;
        }

        int pieces = Math.Max(currentPieces, Math.Max(1, minimum.Value));
        if (tier.MinAmount > 0)
        {
            if (unitPriceMinorUnits <= 0)
            {
                return null;
            }

            int amountPieces = (int)decimal.Ceiling(tier.MinAmount / unitPriceMinorUnits);
            pieces = Math.Max(pieces, amountPieces);
        }

        // Re-checked against the tier maximum: when the first qualifying quantity
        // already exceeds the tier cap, the tier is not achievable and suggests nothing.
        decimal amount = checked((decimal)pieces * unitPriceMinorUnits);
        return VolumeQuantityPolicy.QualifiesTier(discount, tier, pieces, piecesPerCarton, amount)
            ? pieces
            : null;
    }

    private static int RequiredSchemePieces(Discount discount, int piecesPerCarton)
    {
        if (!VolumeQuantityPolicy.IsCarton(discount))
        {
            return discount.MinimumQuantity <= 0 ? 1 : discount.MinimumQuantity;
        }

        if (discount.MinimumQuantity <= 0 || piecesPerCarton <= 0)
        {
            return 1;
        }

        long pieces = (long)discount.MinimumQuantity * piecesPerCarton;
        return pieces > 10_000_000 ? 1 : (int)pieces;
    }

    private static long UnitPrice(long totalMinorUnits, int quantity) =>
        decimal.ToInt64(decimal.Round((decimal)totalMinorUnits / quantity, 0, MidpointRounding.AwayFromZero));
}

public sealed record UpsellLine(Guid ProductId, string ProductName, int Quantity, long UnitPriceMinorUnits);

public sealed record UpsellTier(int MinimumQuantity, decimal Value);

public sealed record UpsellScheme(
    Guid Id,
    string Name,
    DiscountCategory Category,
    PromotionValueKind ValueKind,
    decimal Value,
    long MaximumDiscountMinorUnits,
    int MinimumQuantity,
    IReadOnlySet<Guid> ProductIds,
    IReadOnlyList<UpsellTier> Tiers,
    DateTime? EndsAtUtc = null);

public sealed record UpsellPitch(
    Guid ProductId,
    string ProductName,
    int UsualQuantity,
    int TargetQuantity,
    int AdditionalQuantity,
    string CurrentReward,
    string TargetReward,
    long EstimatedSavingMinorUnits,
    DateTime ExpiresAtUtc);

public static class UpsellPitchCalculator
{
    public static IReadOnlyList<UpsellPitch> Calculate(
        IEnumerable<UpsellLine> lines,
        IEnumerable<UpsellScheme> schemes,
        DateTime? evaluatedAtUtc = null)
    {
        var output = new List<UpsellPitch>();
        DateTime now = evaluatedAtUtc ?? DateTime.UtcNow;
        foreach (UpsellLine line in lines)
        {
            foreach (UpsellScheme scheme in schemes.Where(x =>
                x.Category == DiscountCategory.Volume
                && (x.ProductIds.Count == 0 || x.ProductIds.Contains(line.ProductId))))
            {
                UpsellTier[] steps = VolumeSteps(scheme);
                UpsellTier? target = steps.FirstOrDefault(x => x.MinimumQuantity > line.Quantity);
                if (target is null)
                {
                    continue;
                }

                UpsellTier? current = steps.LastOrDefault(x => x.MinimumQuantity <= line.Quantity);
                long nominal = scheme.ValueKind == PromotionValueKind.Percent
                    ? checked((long)decimal.Round(
                        line.UnitPriceMinorUnits * target.MinimumQuantity * Math.Min(100, target.Value) / 100m,
                        0,
                        MidpointRounding.AwayFromZero))
                    : checked((long)target.Value);
                long saving = scheme.MaximumDiscountMinorUnits > 0
                    ? Math.Min(nominal, scheme.MaximumDiscountMinorUnits)
                    : nominal;
                DateTime normalExpiry = now.AddHours(48);
                DateTime expiry = scheme.EndsAtUtc.HasValue && scheme.EndsAtUtc < normalExpiry
                    ? scheme.EndsAtUtc.Value
                    : normalExpiry;
                output.Add(new UpsellPitch(
                    line.ProductId,
                    line.ProductName,
                    line.Quantity,
                    target.MinimumQuantity,
                    target.MinimumQuantity - line.Quantity,
                    Reward(scheme.ValueKind, current?.Value),
                    Reward(scheme.ValueKind, target.Value),
                    saving,
                    expiry));
            }
        }

        return output.OrderBy(x => x.AdditionalQuantity).ThenBy(x => x.ProductName, StringComparer.Ordinal).ToArray();
    }

    private static UpsellTier[] VolumeSteps(UpsellScheme scheme)
    {
        if (scheme.Tiers.Count > 0)
        {
            return scheme.Tiers.OrderBy(x => x.MinimumQuantity).ToArray();
        }

        return scheme.MinimumQuantity > 0
            ? [new UpsellTier(scheme.MinimumQuantity, scheme.Value)]
            : [];
    }

    private static string Reward(PromotionValueKind kind, decimal? value)
    {
        if (!value.HasValue)
        {
            return string.Empty;
        }

        string suffix = kind == PromotionValueKind.Percent ? "%" : " IRR";
        return $"{value.Value:0.##}{suffix}";
    }
}
