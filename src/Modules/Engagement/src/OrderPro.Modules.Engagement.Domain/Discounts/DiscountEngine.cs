using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using System.Numerics;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record DiscountLine(
    Guid ItemId,
    Guid ProductId,
    Guid? VendorId,
    int Quantity,
    long UnitPriceMinorUnits,
    int PiecesPerCarton,
    IReadOnlySet<Guid> CategoryIds,
    Guid? VendorBranchId = null)
{
    public long TotalMinorUnits => checked(Quantity * UnitPriceMinorUnits);
}

public sealed record DiscountAudience(
    Guid? CustomerId,
    IReadOnlySet<Guid> CustomerCategoryIds,
    IReadOnlySet<Guid> StoreCategoryIds,
    Guid? PaymentMethodId,
    IReadOnlyList<string> CouponCodes);

public sealed record DiscountCandidate(
    Discount Scheme,
    IReadOnlySet<Guid> ProductIds,
    IReadOnlySet<Guid> CategoryIds,
    IReadOnlySet<Guid> CustomerIds,
    IReadOnlySet<Guid> CustomerCategoryIds,
    IReadOnlySet<Guid> StoreCategoryIds,
    IReadOnlySet<Guid> VendorIds,
    IReadOnlyList<DiscountTier> Tiers,
    IReadOnlyDictionary<Guid, int>? ProductQuantities = null);

public sealed record DiscountAllocation(Guid ItemId, long AmountMinorUnits);

public sealed record AppliedDiscount(
    Guid DiscountId,
    string Name,
    string Code,
    long AmountMinorUnits,
    int ReservedQuantity,
    IReadOnlyList<DiscountAllocation> Allocations);

public sealed record DiscountEvaluation(
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TotalMinorUnits,
    IReadOnlyList<AppliedDiscount> Applied);

public static class DiscountAmountAllocator
{
    public static Result<long[]> Allocate(long amount, IReadOnlyList<long> weights)
    {
        if (amount < 0)
        {
            return Result.Failure<long[]>(DiscountErrors.InvalidUsageAmount);
        }

        if (weights.Any(x => x < 0))
        {
            return Result.Failure<long[]>(DiscountErrors.InvalidUsageAmount);
        }

        if (weights.Count == 0)
        {
            return Array.Empty<long>();
        }

        IReadOnlyList<long> effective = weights.Sum() > 0 ? weights : weights.Select(_ => 1L).ToArray();
        long total = effective.Sum();
        long[] parts = new long[effective.Count];
        var fractions = new (int Index, BigInteger Remainder)[effective.Count];
        long allocated = 0;
        for (int i = 0; i < effective.Count; i++)
        {
            BigInteger product = (BigInteger)amount * effective[i];
            parts[i] = (long)(product / total);
            fractions[i] = (i, product % total);
            allocated += parts[i];
        }

        foreach ((int Index, BigInteger Remainder) item in fractions
            .OrderByDescending(x => x.Remainder)
            .ThenBy(x => x.Index)
            .Take(checked((int)(amount - allocated))))
        {
            parts[item.Index]++;
        }

        return parts;
    }

    public static Result<long[]> AllocateCapped(
        long amount,
        IReadOnlyList<long> weights,
        IReadOnlyList<long> capacities)
    {
        if (amount < 0
            || weights.Count != capacities.Count
            || weights.Any(x => x < 0)
            || capacities.Any(x => x < 0))
        {
            return Result.Failure<long[]>(DiscountErrors.InvalidUsageAmount);
        }

        long[] allocated = new long[weights.Count];
        long[] remainingCapacities = capacities.ToArray();
        long eligibleCapacity = weights
            .Select((weight, index) => weight > 0 ? capacities[index] : 0)
            .Sum();
        long remaining = Math.Min(amount, eligibleCapacity);
        while (remaining > 0)
        {
            long[] effectiveWeights = weights
                .Select((weight, index) => remainingCapacities[index] > 0 ? weight : 0)
                .ToArray();
            Result<long[]> proposed = Allocate(remaining, effectiveWeights);
            if (proposed.IsFailure)
            {
                return proposed;
            }

            long granted = 0;
            for (int index = 0; index < proposed.Value.Length; index++)
            {
                long part = Math.Min(proposed.Value[index], remainingCapacities[index]);
                allocated[index] = checked(allocated[index] + part);
                remainingCapacities[index] -= part;
                granted = checked(granted + part);
            }

            if (granted <= 0)
            {
                return Result.Failure<long[]>(DiscountErrors.InvalidUsageAmount);
            }

            remaining -= granted;
        }

        return allocated;
    }
}

public static class DiscountEngine
{
    public static Result<DiscountEvaluation> Evaluate(
        IReadOnlyList<DiscountLine> lines,
        DiscountAudience audience,
        IReadOnlyList<DiscountCandidate> candidates,
        DateTime at)
    {
        if (lines.Count == 0)
        {
            return new DiscountEvaluation(0, 0, 0, []);
        }

        IGrouping<Guid, DiscountLine>[] groups = [.. lines.GroupBy(x => x.VendorBranchId ?? Guid.Empty)];
        if (groups.Length == 1)
        {
            return EvaluateGroup(groups[0].ToArray(), lines, audience, candidates, at);
        }

        var merged = new Dictionary<Guid, AppliedDiscount>();
        long subtotal = 0;
        foreach (IGrouping<Guid, DiscountLine> group in groups)
        {
            Result<DiscountEvaluation> part = EvaluateGroup(
                group.ToArray(),
                lines,
                audience,
                candidates,
                at);
            if (part.IsFailure)
            {
                return part;
            }

            subtotal = checked(subtotal + part.Value.SubtotalMinorUnits);
            foreach (AppliedDiscount applied in part.Value.Applied)
            {
                merged[applied.DiscountId] = merged.TryGetValue(applied.DiscountId, out AppliedDiscount? prior)
                    ? prior with
                    {
                        AmountMinorUnits = checked(prior.AmountMinorUnits + applied.AmountMinorUnits),
                        ReservedQuantity = checked(prior.ReservedQuantity + applied.ReservedQuantity),
                        Allocations = [.. prior.Allocations, .. applied.Allocations]
                    }
                    : applied;
            }
        }

        long discount = merged.Values.Sum(x => x.AmountMinorUnits);
        return new DiscountEvaluation(subtotal, discount, checked(subtotal - discount), [.. merged.Values]);
    }

    private static Result<DiscountEvaluation> EvaluateGroup(
        DiscountLine[] lines,
        IReadOnlyList<DiscountLine> allLines,
        DiscountAudience audience,
        IReadOnlyList<DiscountCandidate> candidates,
        DateTime at)
    {
        if (lines.Length == 0)
        {
            return new DiscountEvaluation(0, 0, 0, []);
        }

        if (lines.Any(x => x.ItemId == Guid.Empty || x.ProductId == Guid.Empty || x.Quantity <= 0 || x.UnitPriceMinorUnits < 0))
        {
            return Result.Failure<DiscountEvaluation>(DiscountErrors.InvalidLines);
        }

        long subtotal = lines.Sum(x => x.TotalMinorUnits);
        HashSet<string> coupons = NormalizeCoupons(audience.CouponCodes);
        var applicable = new List<Calculated>();
        var seenCodedSchemes = new HashSet<string>(StringComparer.Ordinal);
        foreach (DiscountCandidate candidate in candidates.OrderByDescending(x => x.Scheme.Priority).ThenBy(x => x.Scheme.Id))
        {
            Discount discount = candidate.Scheme;
            if (!discount.IsRunning(at) || discount.RequiresCode && !coupons.Contains(discount.Code))
            {
                continue;
            }

            if (discount.RequiresCode && !seenCodedSchemes.Add(discount.Code))
            {
                continue;
            }

            DiscountLine[] scope = candidate.VendorIds.Count == 0
                ? lines.ToArray()
                : lines.Where(x => x.VendorId.HasValue && candidate.VendorIds.Contains(x.VendorId.Value)).ToArray();
            DiscountLine[] qualificationScope = candidate.VendorIds.Count == 0
                ? allLines.ToArray()
                : allLines
                    .Where(x => x.VendorId.HasValue && candidate.VendorIds.Contains(x.VendorId.Value))
                    .ToArray();
            long scopeSubtotal = scope.Sum(x => x.TotalMinorUnits);
            long qualificationSubtotal = discount.Category == DiscountCategory.Combo
                ? qualificationScope.Sum(x => x.TotalMinorUnits)
                : scopeSubtotal;
            if (scope.Length == 0
                || discount.Category != DiscountCategory.Volume
                    && discount.MinimumCartAmount > qualificationSubtotal
                || !AudienceMatches(candidate, audience)
                || discount.Category == DiscountCategory.Payment && audience.PaymentMethodId != discount.PaymentMethodId)
            {
                continue;
            }

            DiscountLine[] eligible = EligibleLines(discount.Category, candidate, scope);

            if (eligible.Length == 0)
            {
                continue;
            }

            if (discount.Category == DiscountCategory.Combo
                && candidate.ProductIds.Count > 0
                && !ComboQuantitiesMatch(candidate, qualificationScope))
            {
                continue;
            }

            if (discount.Category == DiscountCategory.Combo
                && discount.ValueKind == PromotionValueKind.Fixed
                && !ContainsFixedComboAnchor(candidate, scope, qualificationScope))
            {
                continue;
            }

            Calculated calculated = Calculate(discount, candidate.Tiers, lines, eligible, scopeSubtotal);
            if (calculated.Amount > 0 && discount.HasReservableCapacity(calculated.ReservedQuantity))
            {
                applicable.Add(calculated);
            }
        }

        Calculated[] exclusive = applicable.Where(x => x.Discount.IsExclusive).ToArray();
        Calculated[] chosen = exclusive.Length > 0 ? [exclusive[0]] : applicable.ToArray();
        var applied = new List<AppliedDiscount>();
        long[] allocatedByLine = new long[lines.Length];
        long granted = 0;
        foreach (Calculated entry in chosen)
        {
            long[] remainingCapacities = entry.Weights
                .Select((weight, index) => weight <= 0 ? 0 : Math.Max(0, lines[index].TotalMinorUnits - allocatedByLine[index]))
                .ToArray();
            long remainingEligible = remainingCapacities.Sum();
            long amount = Math.Min(entry.Amount, Math.Min(subtotal - granted, remainingEligible));
            if (amount <= 0)
            {
                continue;
            }

            Result<long[]> parts = DiscountAmountAllocator.AllocateCapped(
                amount,
                entry.Weights,
                remainingCapacities);
            if (parts.IsFailure)
            {
                return Result.Failure<DiscountEvaluation>(parts.Error);
            }

            DiscountAllocation[] allocations = lines
                .Select((line, index) => new DiscountAllocation(line.ItemId, parts.Value[index]))
                .ToArray();
            for (int index = 0; index < allocations.Length; index++)
            {
                allocatedByLine[index] = checked(allocatedByLine[index] + allocations[index].AmountMinorUnits);
            }

            applied.Add(new AppliedDiscount(entry.Discount.Id, entry.Discount.Name, entry.Discount.Code, amount, entry.ReservedQuantity, allocations));
            granted = checked(granted + amount);
        }

        return new DiscountEvaluation(subtotal, granted, subtotal - granted, applied);
    }

    private static bool ComboQuantitiesMatch(DiscountCandidate candidate, IReadOnlyList<DiscountLine> scope) =>
        candidate.ProductIds.All(productId =>
        {
            int actual = scope.Where(x => x.ProductId == productId).Sum(x => x.Quantity);
            int required = candidate.ProductQuantities?.GetValueOrDefault(productId) ?? 0;
            return actual > 0 && (required == 0 || actual == required);
        });

    private static bool ContainsFixedComboAnchor(
        DiscountCandidate candidate,
        IReadOnlyList<DiscountLine> branchScope,
        IReadOnlyList<DiscountLine> qualificationScope)
    {
        Guid? anchorItemId = qualificationScope
            .Where(line => candidate.ProductIds.Contains(line.ProductId))
            .Select(line => (Guid?)line.ItemId)
            .OrderBy(itemId => itemId)
            .FirstOrDefault();
        return anchorItemId.HasValue
            && branchScope.Any(line => line.ItemId == anchorItemId.Value);
    }

    private static DiscountLine[] EligibleLines(
        DiscountCategory category,
        DiscountCandidate candidate,
        DiscountLine[] scope) =>
        category switch
        {
            DiscountCategory.Product or DiscountCategory.Volume =>
                scope.Where(x => MatchesProductOrVolumeTarget(candidate, x.ProductId, x.CategoryIds)).ToArray(),
            DiscountCategory.Combo =>
                scope.Where(x =>
                    (candidate.ProductIds.Count == 0 || candidate.ProductIds.Contains(x.ProductId))
                    && (candidate.CategoryIds.Count == 0 || x.CategoryIds.Overlaps(candidate.CategoryIds))).ToArray(),
            _ => scope
        };

    public static bool MatchesProductOrVolumeTarget(
        DiscountCandidate candidate,
        Guid productId,
        IReadOnlySet<Guid> categoryIds)
    {
        if (candidate.ProductIds.Count == 0)
        {
            return true;
        }

        return candidate.ProductIds.Contains(productId)
            && (candidate.CategoryIds.Count == 0 || categoryIds.Overlaps(candidate.CategoryIds));
    }

    public static bool AudienceMatches(DiscountCandidate candidate, DiscountAudience audience) =>
        (candidate.CustomerIds.Count == 0 || audience.CustomerId.HasValue && candidate.CustomerIds.Contains(audience.CustomerId.Value))
        && (candidate.CustomerCategoryIds.Count == 0 || audience.CustomerCategoryIds.Overlaps(candidate.CustomerCategoryIds))
        && (candidate.StoreCategoryIds.Count == 0 || audience.StoreCategoryIds.Overlaps(candidate.StoreCategoryIds));

    private static Calculated Calculate(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        IReadOnlyList<DiscountLine> all,
        IReadOnlyList<DiscountLine> eligible,
        long subtotal)
    {
        long eligibleTotal = eligible.Sum(x => x.TotalMinorUnits);
        int quantity = VolumeQuantityPolicy.Count(discount, eligible);
        decimal nominal;
        HashSet<Guid> weightItemIds;
        if (discount.Category == DiscountCategory.Volume && VolumeQuantityPolicy.IsCarton(discount))
        {
            (nominal, weightItemIds) = CartonVolumeAmount(discount, tiers, eligible);
        }
        else
        {
            nominal = NominalAmount(discount, tiers, eligible, eligibleTotal, quantity, subtotal);
            weightItemIds = eligible.Select(x => x.ItemId).ToHashSet();
        }

        long amount = checked((long)decimal.Round(nominal, 0, MidpointRounding.AwayFromZero));
        if (discount.MaximumDiscountAmount > 0)
        {
            amount = Math.Min(amount, checked((long)discount.MaximumDiscountAmount));
        }

        long cap = discount.Category is DiscountCategory.Product or DiscountCategory.Combo or DiscountCategory.Volume
            ? eligibleTotal
            : subtotal;
        amount = Math.Min(amount, cap);
        long[] weights = all.Select(x => weightItemIds.Contains(x.ItemId) ? x.TotalMinorUnits : 0).ToArray();
        int reservedQuantity = discount.Category == DiscountCategory.Product ? eligible.Sum(x => x.Quantity) : 0;
        return new Calculated(discount, amount, reservedQuantity, weights);
    }

    /// <summary>
    /// Carton-unit volume amount. Each product is judged on its own: the quantities of
    /// its eligible lines are summed and compared with the tier's fractional carton
    /// bounds through that product's real pieces-per-carton (unknown packaging excludes
    /// only that product). Percent applies to every unit of each qualifying product;
    /// a fixed amount is granted once for the best qualifying tier, never per product.
    /// </summary>
    private static (decimal Nominal, HashSet<Guid> WeightItemIds) CartonVolumeAmount(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        IReadOnlyList<DiscountLine> eligible)
    {
        var weightItemIds = new HashSet<Guid>();
        decimal percentNominal = 0;
        DiscountTier? fixedTier = null;
        bool anyQualified = false;
        foreach (IGrouping<Guid, DiscountLine> product in eligible.GroupBy(x => x.ProductId))
        {
            int piecesPerCarton = product.First().PiecesPerCarton;
            if (piecesPerCarton <= 0)
            {
                continue;
            }

            int quantity = product.Sum(x => x.Quantity);
            long productTotal = product.Sum(x => x.TotalMinorUnits);
            DiscountTier? tier = tiers.Count > 0
                ? VolumeQuantityPolicy.SelectTierFor(discount, tiers, quantity, piecesPerCarton, productTotal)
                : null;
            bool qualified = tiers.Count > 0
                ? tier is not null
                : VolumeQuantityPolicy.MeetsSchemeMinimum(discount, quantity, piecesPerCarton);
            if (!qualified)
            {
                continue;
            }

            anyQualified = true;
            weightItemIds.UnionWith(product.Select(x => x.ItemId));
            if (discount.ValueKind == PromotionValueKind.Percent)
            {
                percentNominal += productTotal * Math.Min(100, tier?.Value ?? discount.Value) / 100m;
            }
            else if (tier is not null && (fixedTier is null || IsPreferredFixedTier(tier, fixedTier)))
            {
                fixedTier = tier;
            }
        }

        if (discount.ValueKind == PromotionValueKind.Percent)
        {
            return (percentNominal, weightItemIds);
        }

        if (!anyQualified)
        {
            return (0, weightItemIds);
        }

        return (tiers.Count > 0 ? fixedTier!.Value : discount.Value, weightItemIds);
    }

    private static bool IsPreferredFixedTier(DiscountTier candidate, DiscountTier current)
    {
        int byMinimum = candidate.EffectiveMinimum.CompareTo(current.EffectiveMinimum);
        if (byMinimum != 0)
        {
            return byMinimum > 0;
        }

        if (candidate.MinAmount != current.MinAmount)
        {
            return candidate.MinAmount > current.MinAmount;
        }

        return candidate.Id.CompareTo(current.Id) < 0;
    }

    private static decimal NominalAmount(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        IReadOnlyList<DiscountLine> eligible,
        long eligibleTotal,
        int quantity,
        long subtotal)
    {
        if (discount.Category == DiscountCategory.Volume)
        {
            if (tiers.Count > 0)
            {
                DiscountTier? tier = VolumeQuantityPolicy.SelectTier(tiers, quantity, eligibleTotal);
                if (tier is null)
                {
                    return 0;
                }

                return discount.ValueKind == PromotionValueKind.Percent
                    ? eligibleTotal * Math.Min(100, tier.Value) / 100m
                    : tier.Value;
            }

            if (discount.MinimumQuantity > 0 && quantity < discount.MinimumQuantity)
            {
                return 0;
            }

            if (discount.ValueKind == PromotionValueKind.Percent)
            {
                return eligibleTotal * Math.Min(100, discount.Value) / 100m;
            }

            return discount.MinimumQuantity <= 0
                ? discount.Value
                : discount.Value * (quantity / discount.MinimumQuantity);
        }

        if (discount.Category is DiscountCategory.Product or DiscountCategory.Combo)
        {
            if (discount.Category == DiscountCategory.Combo && discount.ValueKind == PromotionValueKind.Fixed)
            {
                return discount.Value;
            }

            return discount.ValueKind == PromotionValueKind.Percent
                ? eligibleTotal * Math.Min(100, discount.Value) / 100m
                : discount.Value * eligible.Sum(x => x.Quantity);
        }

        return discount.ValueKind == PromotionValueKind.Percent
            ? subtotal * Math.Min(100, discount.Value) / 100m
            : discount.Value;
    }

    private static HashSet<string> NormalizeCoupons(IEnumerable<string> values) =>
        values
            .SelectMany(x => (x ?? string.Empty).Split(','))
            .Select(x => x.Trim().ToUpperInvariant())
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Take(5)
            .ToHashSet(StringComparer.Ordinal);

    private sealed record Calculated(Discount Discount, long Amount, int ReservedQuantity, IReadOnlyList<long> Weights);
}
