using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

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
        && DiscountProductScopePolicy.Matches(candidate, productId, categoryIds)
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
        && DiscountAudiencePolicy.Matches(candidate, audience)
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
        if (VolumeQuantityPolicy.IsRial(discount))
        {
            if (unitPriceMinorUnits <= 0)
            {
                return null;
            }

            int amountPieces = (int)decimal.Ceiling(tier.ThresholdFrom / unitPriceMinorUnits);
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
