using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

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
        var volumeRewards = new List<VolumeRewardDecision>();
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
            volumeRewards.AddRange(part.Value.VolumeRewards);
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
        var seenComboGifts = new HashSet<Guid>();
        return new DiscountEvaluation(subtotal, discount, checked(subtotal - discount), [.. merged.Values])
        {
            VolumeRewards = [.. volumeRewards.Where(reward =>
                reward.TierId != reward.DiscountId
                || reward.RewardKind != "GiftChoice"
                || seenComboGifts.Add(reward.DiscountId))]
        };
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

            DiscountLine[] scope = DiscountBranchScopePolicy.ForCandidate(lines, candidate);
            DiscountLine[] qualificationScope = DiscountBranchScopePolicy.ForCandidate(allLines, candidate);
            long scopeSubtotal = scope.Sum(x => x.TotalMinorUnits);
            long qualificationSubtotal = discount.Category == DiscountCategory.Combo
                ? qualificationScope.Sum(x => x.TotalMinorUnits)
                : scopeSubtotal;
            if (scope.Length == 0
                || discount.MinimumCartAmount > qualificationSubtotal
                || !DiscountAudiencePolicy.Matches(candidate, audience)
                || PaymentCondition.Excludes(discount, audience))
            {
                continue;
            }

            DiscountLine[] eligible = EligibleLines(discount.Category, candidate, scope);
            ComboDiscountRules? comboRules = discount.ComboRules;
            if (comboRules is not null)
            {
                DiscountLine[] comboLines = EligibleLines(discount.Category, candidate, qualificationScope);
                ComboQualification qualification = comboRules.Evaluate(comboLines);
                if (!qualification.IsEligible)
                {
                    continue;
                }

                if (comboRules.RewardScope == ComboRewardScope.QualifiedProducts)
                {
                    var qualifiedProducts = qualification.Products
                        .Where(product => product.Status == ComboProductConditionStatus.Met)
                        .Select(product => product.ProductId)
                        .ToHashSet();
                    eligible = eligible.Where(line => qualifiedProducts.Contains(line.ProductId)).ToArray();
                    comboLines = comboLines.Where(line => qualifiedProducts.Contains(line.ProductId)).ToArray();
                }

                if (!comboRules.IsGiftChoice && discount.ValueKind == PromotionValueKind.Fixed
                    && !ContainsFixedComboAnchor(candidate, eligible, comboLines))
                {
                    continue;
                }
            }

            if (eligible.Length == 0)
            {
                continue;
            }

            if (discount.Category == DiscountCategory.Combo
                && comboRules is null
                && (candidate.ProductIds.Count > 0 && !ComboQuantitiesMatch(candidate, qualificationScope)
                    || discount.ValueKind == PromotionValueKind.Fixed
                        && !ContainsFixedComboAnchor(candidate, scope, qualificationScope)))
            {
                continue;
            }

            Calculated calculated = comboRules is { IsGiftChoice: true }
                ? new Calculated(
                    discount,
                    0,
                    0,
                    new long[lines.Length],
                    VolumeRewards: [new VolumeRewardDecision(
                        discount.Id,
                        eligible[0].VendorId,
                        discount.Id,
                        "Piece",
                        "GiftChoice",
                        null,
                        null,
                        [.. (comboRules.GiftOptions ?? []).Select(option => new VolumeGiftOptionSnapshot(
                            option.OptionId,
                            [.. option.Items.Select(item => new VolumeGiftItemSnapshot(
                                item.ProductId, item.Quantity, item.Unit))]))])])
                : Calculate(discount, candidate.Tiers, lines, eligible, scopeSubtotal);
            bool qualified = calculated.Amount > 0 || calculated.VolumeRewards.Count > 0;
            if (qualified && discount.HasReservableCapacity(calculated.ReservedQuantity))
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

            Result<long[]> parts = entry.PreserveProductShares
                ? DiscountAmountAllocator.AllocatePreservingProductShares(
                    amount,
                    lines,
                    entry.Weights,
                    remainingCapacities)
                : DiscountAmountAllocator.AllocateCapped(
                amount,
                entry.Weights,
                remainingCapacities);
            if (parts.IsFailure)
            {
                return Result.Failure<DiscountEvaluation>(parts.Error);
            }

            long appliedAmount = parts.Value.Sum();
            if (appliedAmount <= 0)
            {
                continue;
            }

            DiscountAllocation[] allocations = lines
                .Select((line, index) => new DiscountAllocation(line.ItemId, parts.Value[index]))
                .ToArray();
            for (int index = 0; index < allocations.Length; index++)
            {
                allocatedByLine[index] = checked(allocatedByLine[index] + allocations[index].AmountMinorUnits);
            }

            applied.Add(new AppliedDiscount(
                entry.Discount.Id,
                entry.Discount.Name,
                entry.Discount.Code,
                appliedAmount,
                entry.ReservedQuantity,
                allocations,
                entry.AppliedTierPercent,
                entry.AppliedTierFixedAmountMinorUnits));
            granted = checked(granted + appliedAmount);
        }

        return new DiscountEvaluation(subtotal, granted, subtotal - granted, applied)
        {
            VolumeRewards = [.. chosen.SelectMany(entry => entry.VolumeRewards)]
        };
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
            DiscountCategory.Volume =>
                scope.Where(x => VolumeSchemeContains(candidate, x.ProductId)).ToArray(),
            DiscountCategory.Product =>
                scope.Where(x => DiscountProductScopePolicy.Matches(candidate, x.ProductId, x.CategoryIds)).ToArray(),
            DiscountCategory.Combo =>
                scope.Where(x =>
                    (candidate.ProductIds.Count == 0 || candidate.ProductIds.Contains(x.ProductId))
                    && (candidate.CategoryIds.Count == 0 || x.CategoryIds.Overlaps(candidate.CategoryIds))).ToArray(),
            _ => scope
        };

    public static bool MatchesProductOrVolumeTarget(
        DiscountCandidate candidate,
        Guid productId,
        IReadOnlySet<Guid> categoryIds) =>
        candidate.Scheme.Category == DiscountCategory.Volume
            ? VolumeSchemeContains(candidate, productId)
            : DiscountProductScopePolicy.Matches(candidate, productId, categoryIds);

    internal static bool VolumeSchemeContains(DiscountCandidate candidate, Guid productId) =>
        candidate.Tiers.Any(tier => tier.ProductIds.Contains(productId));

    public static bool AudienceMatches(DiscountCandidate candidate, DiscountAudience audience) =>
        DiscountAudiencePolicy.Matches(candidate, audience);

    private static Calculated Calculate(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        DiscountLine[] all,
        IReadOnlyList<DiscountLine> eligible,
        long subtotal)
    {
        long eligibleTotal = eligible.Sum(x => x.TotalMinorUnits);
        int reservedQuantity = discount.Category == DiscountCategory.Product ? eligible.Sum(x => x.Quantity) : 0;

        if (discount.Category == DiscountCategory.Volume)
        {
            return tiers.Count == 0
                ? new Calculated(discount, 0, reservedQuantity, new long[all.Length])
                : CalculateIndependentVolumeTiers(discount, tiers, all, scope: eligible, reservedQuantity);
        }

        decimal nominal = NominalAmount(discount, eligible, eligibleTotal, subtotal);
        var weightItemIds = eligible.Select(x => x.ItemId).ToHashSet();

        long rounded = checked((long)decimal.Round(nominal, 0, MidpointRounding.AwayFromZero));
        if (discount.MaximumDiscountAmount > 0)
        {
            rounded = Math.Min(rounded, checked((long)discount.MaximumDiscountAmount));
        }

        long cap = discount.Category is DiscountCategory.Product or DiscountCategory.Combo
            ? eligibleTotal
            : subtotal;
        rounded = Math.Min(rounded, cap);
        long[] weights = all.Select(x => weightItemIds.Contains(x.ItemId) ? x.TotalMinorUnits : 0).ToArray();
        return new Calculated(discount, rounded, reservedQuantity, weights);
    }

    private static decimal NominalAmount(
        Discount discount,
        IReadOnlyList<DiscountLine> eligible,
        long eligibleTotal,
        long subtotal)
    {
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

    private static Calculated CalculateIndependentVolumeTiers(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        DiscountLine[] all,
        IReadOnlyList<DiscountLine> scope,
        int reservedQuantity)
    {
        long scopedCartAmount = scope.Sum(line => line.TotalMinorUnits);
        VolumeTierEligibility[] evaluations =
        [
            .. tiers
                .OrderBy(tier => tier.TierOrder)
                .ThenBy(tier => tier.Id)
                .Select(tier => VolumeTierEligibilityEvaluator.Evaluate(
                    discount.Id,
                    tier,
                    scope,
                    discount.MinimumCartAmount,
                    scopedCartAmount))
        ];
        VolumeTierEligibility? winner = VolumeTierSelector.SelectWinner(evaluations);
        if (winner is null)
        {
            return new Calculated(discount, 0, reservedQuantity, new long[all.Length]);
        }

        DiscountTier tier = tiers.Single(item => item.Id == winner.TierId);
        TierRewardResult reward = TierRewardCalculator.Calculate(discount, tier, scope, winner);
        return ApplyTierReward(
            discount,
            tier,
            all,
            reward.RewardLines,
            reward.RewardLinesTotal,
            reservedQuantity,
            vendorId: null);
    }

    private static Calculated ApplyTierReward(
        Discount discount,
        DiscountTier tier,
        DiscountLine[] all,
        IReadOnlyList<DiscountLine> eligible,
        long eligibleTotal,
        int reservedQuantity,
        Guid? vendorId)
    {
        long[] weights = all
            .Select(line => eligible.Any(item => item.ItemId == line.ItemId) ? line.TotalMinorUnits : 0L)
            .ToArray();
        if (tier.RewardKind == VolumeTierRewardKind.GiftChoice)
        {
            return new Calculated(
                discount,
                0,
                reservedQuantity,
                weights,
                VolumeRewards: [VolumeRewardSnapshot.Create(discount, vendorId, tier, eligible)]);
        }

        long amount = TierGrant(tier, eligibleTotal);
        if (discount.MaximumDiscountAmount > 0)
        {
            amount = Math.Min(amount, checked((long)discount.MaximumDiscountAmount));
        }

        amount = Math.Min(amount, eligibleTotal);
        return new Calculated(
            discount,
            amount,
            reservedQuantity,
            weights,
            AppliedTierPercent: tier.RewardKind == VolumeTierRewardKind.Percent && amount > 0
                ? Math.Min(100m, tier.Percent ?? 0m)
                : null,
            AppliedTierFixedAmountMinorUnits: tier.RewardKind == VolumeTierRewardKind.FixedAmount && amount > 0
                ? amount
                : null);
    }

    private static long TierGrant(DiscountTier tier, long eligibleTotal) =>
        tier.RewardKind switch
        {
            VolumeTierRewardKind.Percent => checked((long)decimal.Round(
                eligibleTotal * Math.Min(100m, tier.Percent ?? 0m) / 100m,
                0,
                MidpointRounding.AwayFromZero)),
            VolumeTierRewardKind.FixedAmount => checked((long)decimal.Round(
                tier.FixedAmount ?? 0m,
                0,
                MidpointRounding.AwayFromZero)),
            _ => 0
        };

    private sealed record Calculated(
        Discount Discount,
        long Amount,
        int ReservedQuantity,
        IReadOnlyList<long> Weights,
        bool PreserveProductShares = false,
        decimal? AppliedTierPercent = null,
        long? AppliedTierFixedAmountMinorUnits = null,
        IReadOnlyList<VolumeRewardDecision>? VolumeRewards = null)
    {
        public IReadOnlyList<VolumeRewardDecision> VolumeRewards { get; init; } = VolumeRewards ?? [];
    }
}

file static class VolumeRewardSnapshot
{
    public static VolumeRewardDecision Create(
        Discount discount,
        Guid? vendorId,
        DiscountTier tier,
        IReadOnlyList<DiscountLine> eligible) =>
        new(
            discount.Id,
            vendorId,
            tier.Id,
            "Stepped",
            tier.RewardKind.ToString(),
            tier.Percent,
            tier.RewardKind == VolumeTierRewardKind.FixedAmount
                ? checked((long)decimal.Round(tier.FixedAmount ?? 0m, 0, MidpointRounding.AwayFromZero))
                : null,
            tier.GiftOptions
                .OrderBy(option => option.SortOrder)
                .ThenBy(option => option.Id)
                .Select(option => new VolumeGiftOptionSnapshot(
                    option.Id,
                    option.Items
                        .OrderBy(item => item.Id)
                        .Select(item => new VolumeGiftItemSnapshot(item.ProductId, item.Quantity, item.Unit))
                        .ToArray()))
                .ToArray(),
            discount.Name,
            tier.MinQuantity,
            tier.TierOrder,
            tier.MinDistinctProducts,
            tier.MaxDistinctProducts,
            DistinctProductConditionPolicy.Count(eligible));
}
