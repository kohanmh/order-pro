using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record LadderProgress(
    bool ShowProgress,
    bool IsActive,
    int CountedQuantity,
    string UnitLabel,
    int? TargetQuantity,
    string TargetLabel,
    int RemainingQuantity,
    int ProgressPercent,
    string ActiveLabel);

public static class LadderProgressPolicy
{
    public static LadderProgress? Calculate(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        int cartPieces,
        int piecesPerCarton)
    {
        if (discount.Category != DiscountCategory.Volume)
        {
            return null;
        }

        if (discount.QuantityUnit == DiscountQuantityUnit.Box && piecesPerCarton <= 0)
        {
            return new LadderProgress(false, false, 0, "باکس", null, string.Empty, 0, 0, string.Empty);
        }

        int counted = discount.QuantityUnit == DiscountQuantityUnit.Box
            ? cartPieces / piecesPerCarton
            : cartPieces;
        string unit = VolumeQuantityPolicy.PersianUnit(discount);
        if (tiers.Count == 0)
        {
            if (discount.MinimumQuantity <= 0)
            {
                return new LadderProgress(false, false, counted, unit, null, string.Empty, 0, 0, string.Empty);
            }

            bool active = counted >= discount.MinimumQuantity;
            int flatRemaining = Math.Max(0, discount.MinimumQuantity - counted);
            return new LadderProgress(
                true,
                active,
                counted,
                unit,
                discount.MinimumQuantity,
                Reward(discount, discount.Value),
                flatRemaining,
                active ? 100 : Math.Min(99, counted * 100 / discount.MinimumQuantity),
                active ? Reward(discount, discount.Value) : string.Empty);
        }

        DiscountTier[] ordered = tiers.OrderBy(x => x.MinQuantity).ThenBy(x => x.Id).ToArray();
        DiscountTier? activeTier = ordered
            .Where(x => x.MinQuantity <= counted && (x.MaxQuantity == 0 || counted <= x.MaxQuantity))
            .OrderByDescending(x => x.MinQuantity)
            .FirstOrDefault();
        DiscountTier? target = ordered.FirstOrDefault(x => x.MinQuantity > counted);
        if (target is null)
        {
            return new LadderProgress(
                true,
                activeTier is not null,
                counted,
                unit,
                activeTier?.MinQuantity,
                string.Empty,
                0,
                100,
                activeTier is null ? string.Empty : Reward(discount, activeTier.Value));
        }

        int remaining = Math.Max(0, target.MinQuantity - counted);
        return new LadderProgress(
            true,
            activeTier is not null,
            counted,
            unit,
            target.MinQuantity,
            Reward(discount, target.Value),
            remaining,
            Math.Min(99, counted * 100 / target.MinQuantity),
            activeTier is null ? string.Empty : Reward(discount, activeTier.Value));
    }

    private static string Reward(Discount discount, decimal value) =>
        $"{value:0.##}{(discount.ValueKind == PromotionValueKind.Percent ? "٪" : " ریال")}";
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
                result = volume;
                final = volumeUnit;
                suggestedQuantity = volumeQuantity;
            }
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
        decimal maxMargin = MaxMarginPercent(
            appliedCandidates,
            quantity,
            checked(unitPriceMinorUnits * quantity),
            percent);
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

    private static decimal MaxMarginPercent(
        IReadOnlyList<DiscountCandidate> applied,
        int quantity,
        long lineSubtotalMinorUnits,
        decimal effectivePercent)
    {
        decimal max = 0m;
        foreach (DiscountCandidate candidate in applied)
        {
            Discount scheme = candidate.Scheme;
            if (scheme.ValueKind != PromotionValueKind.Percent)
            {
                continue;
            }

            decimal value = scheme.Value;
            if (scheme.Category == DiscountCategory.Volume && candidate.Tiers.Count > 0)
            {
                DiscountTier? tier = VolumeQuantityPolicy.SelectTier(
                    candidate.Tiers,
                    quantity,
                    lineSubtotalMinorUnits);
                if (tier is not null)
                {
                    value = tier.Value;
                }
            }

            max = Math.Max(max, Math.Min(100m, value));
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
                needed = Math.Max(needed, PiecesForCounted(discount, discount.MinimumQuantity, piecesPerCarton));
                continue;
            }

            foreach (DiscountTier tier in candidate.Tiers
                .OrderBy(x => x.MinQuantity)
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
        int minCounted = Math.Max(1, tier.MinQuantity);
        int pieces = Math.Max(currentPieces, PiecesForCounted(discount, minCounted, piecesPerCarton));
        if (pieces <= 0)
        {
            return null;
        }

        if (tier.MinAmount > 0)
        {
            if (unitPriceMinorUnits <= 0)
            {
                return null;
            }

            int amountPieces = (int)decimal.Ceiling(tier.MinAmount / unitPriceMinorUnits);
            pieces = Math.Max(pieces, amountPieces);
        }

        var line = new DiscountLine(
            Guid.Empty,
            Guid.Empty,
            null,
            pieces,
            unitPriceMinorUnits,
            piecesPerCarton,
            new HashSet<Guid>());
        int counted = VolumeQuantityPolicy.Count(discount, [line]);
        decimal amount = checked((decimal)pieces * unitPriceMinorUnits);
        return tier.Qualifies(counted, amount) ? pieces : null;
    }

    private static int PiecesForCounted(Discount discount, int counted, int piecesPerCarton)
    {
        if (counted <= 0)
        {
            return 1;
        }

        if (discount.QuantityUnit != DiscountQuantityUnit.Box)
        {
            return counted;
        }

        return piecesPerCarton > 0 ? checked(counted * piecesPerCarton) : 0;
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
