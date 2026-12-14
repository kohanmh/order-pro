using System.Numerics;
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
                || discount.Category != DiscountCategory.Volume
                    && discount.MinimumCartAmount > qualificationSubtotal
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
            DiscountCategory.Product or DiscountCategory.Volume =>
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
        DiscountProductScopePolicy.Matches(candidate, productId, categoryIds);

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

        if (discount.Category == DiscountCategory.Volume && tiers.Count > 0)
        {
            return VolumeQuantityPolicy.IsCarton(discount)
                ? CalculateCartonTiers(discount, tiers, all, eligible, reservedQuantity)
                : CalculateScalarTiers(discount, tiers, all, eligible, eligibleTotal, reservedQuantity);
        }

        if (discount.Category == DiscountCategory.Volume
            && VolumeQuantityPolicy.IsCarton(discount)
            && discount.ValueKind == PromotionValueKind.Percent)
        {
            (long[] intendedByLine, decimal? appliedPercent) =
                CartonPercentIntendedByLine(discount, tiers, all, eligible);
            long amount = intendedByLine.Sum();
            if (discount.MaximumDiscountAmount > 0)
            {
                amount = Math.Min(amount, checked((long)discount.MaximumDiscountAmount));
            }

            amount = Math.Min(amount, eligibleTotal);
            if (amount < intendedByLine.Sum() && intendedByLine.Sum() > 0)
            {
                Result<long[]> scaled = DiscountAmountAllocator.AllocatePreservingProductShares(
                    amount,
                    all,
                    intendedByLine,
                    intendedByLine.Select((intended, index) =>
                        intended > 0 ? all[index].TotalMinorUnits : 0L).ToArray());
                if (scaled.IsSuccess)
                {
                    intendedByLine = scaled.Value;
                    amount = intendedByLine.Sum();
                }
            }

            return new Calculated(
                discount,
                amount,
                reservedQuantity,
                intendedByLine,
                PreserveProductShares: true,
                AppliedTierPercent: amount > 0 ? appliedPercent : null);
        }

        int quantity = VolumeQuantityPolicy.Count(discount, eligible);
        decimal nominal;
        HashSet<Guid> weightItemIds;
        long? appliedFixedAmount = null;
        if (discount.Category == DiscountCategory.Volume && VolumeQuantityPolicy.IsCarton(discount))
        {
            (nominal, weightItemIds, appliedFixedAmount) = CartonFixedAmount(discount, tiers, eligible);
        }
        else
        {
            nominal = NominalAmount(discount, tiers, eligible, eligibleTotal, quantity, subtotal);
            weightItemIds = eligible.Select(x => x.ItemId).ToHashSet();
        }

        long rounded = checked((long)decimal.Round(nominal, 0, MidpointRounding.AwayFromZero));
        if (discount.MaximumDiscountAmount > 0)
        {
            rounded = Math.Min(rounded, checked((long)discount.MaximumDiscountAmount));
        }

        long cap = discount.Category is DiscountCategory.Product or DiscountCategory.Combo or DiscountCategory.Volume
            ? eligibleTotal
            : subtotal;
        rounded = Math.Min(rounded, cap);
        long[] weights = all.Select(x => weightItemIds.Contains(x.ItemId) ? x.TotalMinorUnits : 0).ToArray();
        return new Calculated(
            discount,
            rounded,
            reservedQuantity,
            weights,
            // After MaximumDiscountAmount / eligible caps, reported fixed reward matches applied money.
            AppliedTierFixedAmountMinorUnits: rounded > 0 && appliedFixedAmount is not null
                ? rounded
                : null);
    }

    /// <summary>
    /// Per-line intended percent amounts for carton volume. Eligible products pool an
    /// exact carton share (quantity÷pack) to pick one tier; that percent then applies to
    /// every eligible line base. Unknown packaging contributes 0 cartons and does not
    /// block measurable products; once a tier is selected it still shares in the money split.
    /// </summary>
    private static (long[] Intended, decimal? AppliedPercent) CartonPercentIntendedByLine(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        DiscountLine[] all,
        IReadOnlyList<DiscountLine> eligible)
    {
        long[] intended = new long[all.Length];
        decimal? appliedPercent = null;
        foreach (IGrouping<Guid?, DiscountLine> vendor in eligible.GroupBy(line => line.VendorId))
        {
            decimal? vendorPercent = AllocateCartonPercent(discount, tiers, all, [.. vendor], intended);
            if (vendorPercent is decimal percent)
            {
                appliedPercent = appliedPercent is decimal current
                    ? Math.Max(current, percent)
                    : percent;
            }
        }

        return (intended, appliedPercent);
    }

    private static decimal? AllocateCartonPercent(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        DiscountLine[] all,
        DiscountLine[] eligible,
        long[] intended)
    {
        (BigInteger shareNumerator, BigInteger shareDenominator) =
            PositiveFractionMath.Sum(eligible.Select(line => (line.Quantity, line.PiecesPerCarton)));
        long eligibleTotal = eligible.Sum(line => line.TotalMinorUnits);

        DiscountTier? tier = tiers.Count > 0
            ? VolumeQuantityPolicy.SelectTierForCartonShare(
                discount,
                tiers,
                shareNumerator,
                shareDenominator,
                eligibleTotal)
            : null;
        bool qualified = tiers.Count > 0
            ? tier is not null
            : VolumeQuantityPolicy.MeetsSchemeMinimumShare(discount, shareNumerator, shareDenominator);
        if (!qualified || eligibleTotal <= 0)
        {
            return null;
        }

        decimal percent = Math.Min(100, tier?.Value ?? discount.Value);
        long schemeAmount = checked((long)decimal.Round(
            eligibleTotal * percent / 100m,
            0,
            MidpointRounding.AwayFromZero));
        if (schemeAmount <= 0)
        {
            return null;
        }

        var eligibleIds = eligible.Select(line => line.ItemId).ToHashSet();
        long[] lineWeights = all
            .Select(line => eligibleIds.Contains(line.ItemId) ? line.TotalMinorUnits : 0L)
            .ToArray();
        Result<long[]> split = DiscountAmountAllocator.Allocate(schemeAmount, lineWeights);
        if (split.IsFailure)
        {
            return null;
        }

        for (int index = 0; index < intended.Length; index++)
        {
            intended[index] += split.Value[index];
        }

        return percent;
    }

    /// <summary>
    /// Carton-unit fixed amount. Eligible products in the same vendor (and branch
    /// outer scope) pool an exact carton share to pick one tier—same gate as
    /// <see cref="AllocateCartonPercent"/>. The tier/scheme fixed value is granted
    /// once for that pool and later split across eligible line bases.
    /// </summary>
    private static (decimal Nominal, HashSet<Guid> WeightItemIds, long? AppliedFixedAmount) CartonFixedAmount(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        IReadOnlyList<DiscountLine> eligible)
    {
        var weightItemIds = new HashSet<Guid>();
        decimal nominal = 0m;
        long? appliedFixedAmount = null;
        foreach (IGrouping<Guid?, DiscountLine> vendor in eligible.GroupBy(line => line.VendorId))
        {
            DiscountLine[] vendorEligible = [.. vendor];
            (BigInteger shareNumerator, BigInteger shareDenominator) =
                PositiveFractionMath.Sum(vendorEligible.Select(line => (line.Quantity, line.PiecesPerCarton)));
            long eligibleTotal = vendorEligible.Sum(line => line.TotalMinorUnits);

            DiscountTier? tier = tiers.Count > 0
                ? VolumeQuantityPolicy.SelectTierForCartonShare(
                    discount,
                    tiers,
                    shareNumerator,
                    shareDenominator,
                    eligibleTotal)
                : null;
            bool qualified = tiers.Count > 0
                ? tier is not null
                : VolumeQuantityPolicy.MeetsSchemeMinimumShare(
                    discount,
                    shareNumerator,
                    shareDenominator);
            if (!qualified)
            {
                continue;
            }

            weightItemIds.UnionWith(vendorEligible.Select(line => line.ItemId));
            decimal grant = tiers.Count > 0 ? tier!.Value : discount.Value;
            nominal = checked(nominal + grant);
            long grantMinor = checked((long)decimal.Round(grant, 0, MidpointRounding.AwayFromZero));
            appliedFixedAmount = appliedFixedAmount is long current
                ? checked(current + grantMinor)
                : grantMinor;
        }

        return (nominal, weightItemIds, appliedFixedAmount);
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

    private static Calculated CalculateScalarTiers(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        DiscountLine[] all,
        IReadOnlyList<DiscountLine> eligible,
        long eligibleTotal,
        int reservedQuantity)
    {
        int quantity = eligible.Sum(line => line.Quantity);
        DiscountTier? tier = VolumeQuantityPolicy.IsRial(discount)
            ? VolumeQuantityPolicy.SelectTierFor(discount, tiers, quantity, 0, eligibleTotal)
            : VolumeQuantityPolicy.SelectTier(tiers, quantity, eligibleTotal);
        if (tier is null)
        {
            return new Calculated(discount, 0, reservedQuantity, new long[all.Length]);
        }

        return ApplyTierReward(discount, tier, all, eligible, eligibleTotal, reservedQuantity, vendorId: null);
    }

    private static Calculated CalculateCartonTiers(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        DiscountLine[] all,
        IReadOnlyList<DiscountLine> eligible,
        int reservedQuantity)
    {
        long[] intended = new long[all.Length];
        var rewards = new List<VolumeRewardDecision>();
        decimal? appliedPercent = null;
        long? appliedFixed = null;
        foreach (IGrouping<Guid?, DiscountLine> vendor in eligible.GroupBy(line => line.VendorId))
        {
            DiscountLine[] vendorEligible = [.. vendor];
            (BigInteger shareNumerator, BigInteger shareDenominator) =
                PositiveFractionMath.Sum(vendorEligible.Select(line => (line.Quantity, line.PiecesPerCarton)));
            long vendorTotal = vendorEligible.Sum(line => line.TotalMinorUnits);
            DiscountTier? tier = VolumeQuantityPolicy.SelectTierForCartonShare(
                discount,
                tiers,
                shareNumerator,
                shareDenominator,
                vendorTotal);
            if (tier is null || vendorTotal <= 0 && tier.RewardKind != VolumeTierRewardKind.GiftChoice)
            {
                continue;
            }

            if (tier.RewardKind == VolumeTierRewardKind.GiftChoice)
            {
                rewards.Add(VolumeRewardSnapshot.Create(discount, vendor.Key, tier));
                continue;
            }

            long grant = TierGrant(tier, vendorTotal);
            if (grant <= 0)
            {
                continue;
            }

            AddGrant(all, vendorEligible, intended, grant);
            if (tier.RewardKind == VolumeTierRewardKind.Percent)
            {
                decimal percent = Math.Min(100m, tier.Percent ?? 0m);
                appliedPercent = appliedPercent is decimal current ? Math.Max(current, percent) : percent;
            }
            else
            {
                appliedFixed = appliedFixed is long current ? checked(current + grant) : grant;
            }
        }

        long amount = intended.Sum();
        if (discount.MaximumDiscountAmount > 0)
        {
            amount = Math.Min(amount, checked((long)discount.MaximumDiscountAmount));
        }

        long eligibleTotal = eligible.Sum(line => line.TotalMinorUnits);
        amount = Math.Min(amount, eligibleTotal);
        if (amount < intended.Sum() && intended.Sum() > 0)
        {
            Result<long[]> scaled = DiscountAmountAllocator.AllocatePreservingProductShares(
                amount,
                all,
                intended,
                intended.Select((value, index) => value > 0 ? all[index].TotalMinorUnits : 0L).ToArray());
            if (scaled.IsSuccess)
            {
                intended = scaled.Value;
                amount = intended.Sum();
            }
        }

        return new Calculated(
            discount,
            amount,
            reservedQuantity,
            intended,
            PreserveProductShares: true,
            AppliedTierPercent: amount > 0 ? appliedPercent : null,
            // Cap/rescale may shrink grants; metadata must match the final applied amount.
            AppliedTierFixedAmountMinorUnits: amount > 0 && appliedFixed is not null ? amount : null,
            VolumeRewards: rewards);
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
                VolumeRewards: [VolumeRewardSnapshot.Create(discount, vendorId, tier)]);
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

    private static void AddGrant(
        DiscountLine[] all,
        IReadOnlyList<DiscountLine> eligible,
        long[] intended,
        long grant)
    {
        var eligibleIds = eligible.Select(line => line.ItemId).ToHashSet();
        long[] lineWeights = all
            .Select(line => eligibleIds.Contains(line.ItemId) ? line.TotalMinorUnits : 0L)
            .ToArray();
        Result<long[]> split = DiscountAmountAllocator.Allocate(grant, lineWeights);
        if (split.IsFailure)
        {
            return;
        }

        for (int index = 0; index < intended.Length; index++)
        {
            intended[index] += split.Value[index];
        }
    }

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
    public static VolumeRewardDecision Create(Discount discount, Guid? vendorId, DiscountTier tier) =>
        new(
            discount.Id,
            vendorId,
            tier.Id,
            discount.QuantityUnit.ToString(),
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
                .ToArray(), discount.Name, tier.MinQuantity);
}
