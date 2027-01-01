using System.Numerics;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Suggests quantity changes against each volume tier's own products and basis.
/// The winning tier is later confirmed by the discount quote.
/// </summary>
internal static class IndependentVolumeSuggestionPlanner
{
    internal static bool IsIndependent(DiscountCartonVolumeCandidate scheme) =>
        scheme.Tiers.Count > 0
        && scheme.Tiers.All(tier =>
            tier.TierOrder > 0
            && tier.ProductIds is { Count: > 0 });

    internal static CandidateTargetPlan[] Build(
        IEnumerable<DiscountCartonVolumeCandidate> schemes,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        DiscountCartonVolumeCandidate[] independent =
        [
            .. schemes
                .Where(IsIndependent)
                .GroupBy(scheme => scheme.DiscountId)
                .Select(group => group.First())
        ];
        if (independent.Length == 0)
        {
            return [];
        }

        var plans = new List<CandidateTargetPlan>();
        IEnumerable<IGrouping<(Guid VendorId, Guid VendorBranchId), Candidate>> scopes = candidates
            .Where(candidate => vendorBranchId is not Guid branch || candidate.Offer.VendorBranchId == branch)
            .GroupBy(candidate => (candidate.Offer.VendorId, candidate.Offer.VendorBranchId));
        foreach (IGrouping<(Guid VendorId, Guid VendorBranchId), Candidate> scope in scopes)
        {
            Candidate[] scoped = [.. scope];
            foreach (DiscountCartonVolumeCandidate scheme in independent)
            {
                int winnerOrder = WinningOrder(scheme, scoped);
                foreach (DiscountCartonVolumeTier tier in scheme.Tiers
                    .Where(tier => tier.TierOrder > winnerOrder && HasOpenCondition(tier))
                    .OrderBy(tier => tier.TierOrder))
                {
                    AddTierPlans(plans, scheme, tier, scoped, allowedProductIds);
                }
            }
        }

        return
        [
            .. plans
                .GroupBy(plan => new { plan.Candidate.ItemId, plan.TargetQuantity, plan.CartonDiscountId })
                .Select(group => group.First())
                .OrderBy(plan => plan.TargetQuantity)
                .ThenBy(plan => plan.Candidate.ItemId)
        ];
    }

    private static int WinningOrder(DiscountCartonVolumeCandidate scheme, Candidate[] scoped)
    {
        int winner = 0;
        foreach (DiscountCartonVolumeTier tier in scheme.Tiers.OrderBy(item => item.TierOrder))
        {
            if (IsEligible(tier, scoped))
            {
                winner = Math.Max(winner, tier.TierOrder);
            }
        }

        return winner;
    }

    private static bool IsEligible(DiscountCartonVolumeTier tier, Candidate[] scoped)
    {
        Candidate[] eligible = Qualified(tier, scoped, existingOnly: true);
        if (eligible.Length == 0 || !RequiredProductsSatisfied(tier, scoped) || !PurchaseSatisfied(tier, eligible) || !DistinctSatisfied(tier, eligible))
        {
            return false;
        }

        return true;
    }

    private static void AddTierPlans(
        List<CandidateTargetPlan> plans,
        DiscountCartonVolumeCandidate scheme,
        DiscountCartonVolumeTier tier,
        Candidate[] scoped,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        HashSet<Guid> products = [.. tier.ProductIds ?? []];
        Candidate[] tierScope =
        [
            .. scoped.Where(candidate => products.Contains(candidate.Offer.ProductId)
                && (MinCartons(tier) is null && MaxCartons(tier) is null
                    || candidate.Facts.PiecesPerCarton > 0))
        ];
        Candidate[] tierCandidates =
        [
            .. tierScope.Where(candidate =>
                allowedProductIds is null || allowedProductIds.Contains(candidate.Offer.ProductId))
        ];
        Candidate[] existing = Qualified(tier, tierScope, existingOnly: true);
        decimal? currentShare = CurrentShare(tier, existing);
        int distinct = DistinctCount(existing);
        bool purchaseMet = PurchaseSatisfied(tier, existing);
        bool distinctMissing = tier.MinDistinctProducts is int minDistinct && distinct < minDistinct;
        bool maxReached = tier.MaxDistinctProducts is int maxDistinct && distinct >= maxDistinct;
        foreach (Candidate candidate in tierCandidates)
        {
            if (distinctMissing && purchaseMet && candidate.IsExisting)
            {
                continue;
            }

            if (maxReached && !candidate.IsExisting)
            {
                continue;
            }

            int? needed = NeededQuantity(tier, candidate, existing);
            if (needed is null && (purchaseMet && distinctMissing || !HasOpenCondition(tier)))
            {
                needed = Math.Max(candidate.Quantity, 1);
            }
            if (needed is null || needed.Value <= candidate.CurrentQuantity)
            {
                continue;
            }

            int target = DiscountSuggestionTargetPolicy.Resolve(
                candidate.IsExisting,
                candidate.CurrentQuantity,
                candidate.Quantity,
                Math.Max(candidate.Quantity, needed.Value),
                candidate.Facts.PackSize,
                candidate.Facts.MaxOrderQuantity);
            if (target <= candidate.CurrentQuantity || !ReachesTier(tier, candidate, existing, target))
            {
                continue;
            }

            bool percent = string.Equals(tier.RewardKind, "Percent", StringComparison.OrdinalIgnoreCase)
                || tier.RewardKind is null && scheme.IsPercentReward;
            decimal? tierPercent = percent ? tier.Value : null;
            long? tierFixed = percent || string.Equals(tier.RewardKind, "GiftChoice", StringComparison.OrdinalIgnoreCase)
                ? null
                : checked((long)decimal.Round(tier.Value, 0, MidpointRounding.AwayFromZero));
            plans.Add(new CandidateTargetPlan(
                candidate,
                target,
                scheme.DiscountId,
                scheme.Name,
                currentShare,
                tier.MinQuantity,
                tierPercent,
                tierFixed,
                tier.TierId == Guid.Empty ? null : tier.TierId,
                tier.CalculationBasis,
                tier.RewardKind,
                tier.MinDistinctProducts,
                tier.MaxDistinctProducts));
        }
    }

    private static int? NeededQuantity(
        DiscountCartonVolumeTier tier,
        Candidate candidate,
        Candidate[] existing)
    {
        int? needed = null;
        if (ProductCondition(tier, candidate.Offer.ProductId) is { } productCondition)
        {
            int productNeed = productCondition.MinQuantity ?? 1;
            needed = needed is int currentNeed ? Math.Max(currentNeed, productNeed) : productNeed;
        }

        if (MinPieces(tier) is int minPieces)
        {
            decimal otherUnits = existing
                .Where(item => item.ItemId != candidate.ItemId)
                .Sum(item => (decimal)item.CurrentQuantity);
            decimal missing = minPieces - otherUnits;
            int quantityNeed = candidate.CurrentQuantity;
            if (missing > 0)
            {
                quantityNeed = missing > int.MaxValue
                    ? int.MaxValue
                    : (int)decimal.Ceiling(missing);
            }

            needed = needed is int currentNeed ? Math.Max(currentNeed, quantityNeed) : quantityNeed;
        }

        if (MinCartons(tier) is decimal minCartons)
        {
            if (candidate.Facts.PiecesPerCarton <= 0)
            {
                return null;
            }

            (BigInteger numerator, BigInteger denominator) = PositiveFractionMath.Sum(
                existing.Where(item => item.ItemId != candidate.ItemId && item.Facts.PiecesPerCarton > 0)
                    .Select(item => (item.CurrentQuantity, item.Facts.PiecesPerCarton)));
            int? cartonNeed = PositiveFractionMath.UnitsToReachMinimum(
                numerator,
                denominator,
                minCartons,
                candidate.Facts.PiecesPerCarton);
            if (cartonNeed is null)
            {
                return null;
            }

            needed = needed is int currentNeed ? Math.Max(currentNeed, cartonNeed.Value) : cartonNeed.Value;
        }

        if (MinAmount(tier) is decimal minAmount)
        {
            decimal other = existing
                .Where(item => item.ItemId != candidate.ItemId)
                .Sum(item => (decimal)item.CurrentQuantity * NetUnitPrice(item));
            decimal remaining = minAmount - other;
            long unit = NetUnitPrice(candidate);
            if (unit <= 0)
            {
                return null;
            }

            int amountNeed = candidate.CurrentQuantity;
            if (remaining > 0)
            {
                decimal pieces = decimal.Ceiling(remaining / unit);
                amountNeed = pieces > int.MaxValue ? int.MaxValue : (int)pieces;
            }

            needed = needed is int currentNeed ? Math.Max(currentNeed, amountNeed) : amountNeed;
        }

        if (needed is int resolved)
        {
            return resolved;
        }

        return candidate.IsExisting ? candidate.CurrentQuantity : Math.Max(candidate.Quantity, 1);
    }

    private static decimal? CurrentShare(DiscountCartonVolumeTier tier, Candidate[] existing)
    {
        if (MinCartons(tier) is null && MaxCartons(tier) is null)
        {
            return null;
        }

        Candidate[] measurable = [.. existing.Where(item => item.Facts.PiecesPerCarton > 0)];
        if (measurable.Length != existing.Length)
        {
            existing = measurable;
        }

        (BigInteger numerator, BigInteger denominator) = PositiveFractionMath.Sum(
            existing.Select(item => (item.CurrentQuantity, item.Facts.PiecesPerCarton)));
        return PositiveFractionMath.ToDisplayDecimal(numerator, denominator, 1000);
    }

    private static bool ReachesTier(
        DiscountCartonVolumeTier tier,
        Candidate candidate,
        Candidate[] existing,
        int target)
    {
        Candidate[] after =
        [
            .. existing.Where(item => item.ItemId != candidate.ItemId),
            candidate with { CurrentQuantity = target }
        ];
        return PurchaseSatisfied(tier, after) && DistinctSatisfied(tier, after);
    }

    internal static ComboTargetPlan[] BuildCombinations(
        IEnumerable<DiscountCartonVolumeCandidate> schemes,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        DiscountCartonVolumeCandidate[] independent =
        [
            .. schemes
                .Where(IsIndependent)
                .GroupBy(scheme => scheme.DiscountId)
                .Select(group => group.First())
        ];
        if (independent.Length == 0)
        {
            return [];
        }

        var plans = new List<ComboTargetPlan>();
        IEnumerable<IGrouping<(Guid VendorId, Guid VendorBranchId), Candidate>> scopes = candidates
            .Where(candidate => vendorBranchId is not Guid branch || candidate.Offer.VendorBranchId == branch)
            .GroupBy(candidate => (candidate.Offer.VendorId, candidate.Offer.VendorBranchId));
        foreach (IGrouping<(Guid VendorId, Guid VendorBranchId), Candidate> scope in scopes)
        {
            Candidate[] scoped = [.. scope];
            foreach (DiscountCartonVolumeCandidate scheme in independent)
            {
                int winnerOrder = WinningOrder(scheme, scoped);
                foreach (DiscountCartonVolumeTier tier in scheme.Tiers
                    .Where(tier => tier.TierOrder > winnerOrder && HasOpenCondition(tier))
                    .OrderBy(tier => tier.TierOrder))
                {
                    AddCombinationPlans(plans, scheme, tier, scoped, allowedProductIds);
                }
            }
        }

        return [.. plans];
    }

    internal const int CandidatePoolSize = 20;
    internal const int BeamWidth = 30;
    internal const int MaxCombinationProducts = 3;
    internal const int MaxCombinationPlansPerTier = 8;

    private static void AddCombinationPlans(
        List<ComboTargetPlan> plans,
        DiscountCartonVolumeCandidate scheme,
        DiscountCartonVolumeTier tier,
        Candidate[] scoped,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        HashSet<Guid> products = [.. tier.ProductIds ?? []];
        Candidate[] existing =
        [
            .. scoped.Where(candidate => candidate.IsExisting && products.Contains(candidate.Offer.ProductId))
        ];
        Candidate[] pool = SelectCombinationPool(tier, scoped, products, existing, allowedProductIds);
        if (pool.Length < 2)
        {
            return;
        }

        List<CombinationState> beam = [new CombinationState([], [], 0)];
        var accepted = new List<(long Cost, int Changes, ComboTargetPlan Plan)>();
        for (int depth = 1; depth <= MaxCombinationProducts; depth++)
        {
            var expanded = new List<CombinationState>();
            foreach (CombinationState state in beam)
            {
                for (int index = state.LastIndex + 1; index < pool.Length; index++)
                {
                    CombinationState? next = Expand(tier, pool, existing, state, index);
                    if (next is null)
                    {
                        continue;
                    }

                    expanded.Add(next);
                    if (next.Targets.Length >= 2 && CombinationReaches(tier, existing, pool, next))
                    {
                        accepted.Add((
                            next.Cost,
                            next.Targets.Length,
                            new ComboTargetPlan(
                                scheme.DiscountId,
                                scheme.Name,
                                [.. next.Targets.Select((target, offset) =>
                                    PlanTarget(pool[next.Indexes[offset]], target, scheme, tier, existing))],
                                Guid.NewGuid())));
                    }
                }
            }

            beam =
            [
                .. expanded
                    .Where(state => state.Targets.Length < MaxCombinationProducts
                        && !CombinationReaches(tier, existing, pool, state))
                    .OrderBy(state => state.Cost)
                    .ThenBy(state => state.Targets.Length)
                    .ThenBy(state => pool[state.Indexes[0]].Offer.ProductId)
                    .Take(BeamWidth)
            ];
            if (beam.Count == 0)
            {
                break;
            }
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach ((long _, int _, ComboTargetPlan plan) in accepted
            .OrderBy(item => item.Cost)
            .ThenBy(item => item.Changes)
            .ThenBy(item => item.Plan.Targets.Count(target => target.Candidate.IsExisting))
            .ThenBy(item => string.Join("|", item.Plan.Targets.Select(target => target.Candidate.Offer.ProductId).Order())))
        {
            string key = string.Join(
                "|",
                plan.Targets
                    .OrderBy(target => target.Candidate.Offer.ProductId)
                    .Select(target => $"{target.Candidate.Offer.ProductId:D}:{target.TargetQuantity}"));
            if (!seen.Add(key) || IsDominated(plan, accepted.Select(item => item.Plan)))
            {
                continue;
            }

            plans.Add(plan);
            if (plans.Count(item => item.DiscountId == scheme.DiscountId) >= MaxCombinationPlansPerTier)
            {
                break;
            }
        }
    }

    private static Candidate[] SelectCombinationPool(
        DiscountCartonVolumeTier tier,
        Candidate[] scoped,
        HashSet<Guid> products,
        Candidate[] existing,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        Candidate[] eligible =
        [
            .. scoped.Where(candidate => products.Contains(candidate.Offer.ProductId)
                && (MinCartons(tier) is null && MaxCartons(tier) is null
                    || candidate.Facts.PiecesPerCarton > 0)
                && (allowedProductIds is null || allowedProductIds.Contains(candidate.Offer.ProductId)))
        ];
        return
        [
            .. eligible
                .OrderByDescending(candidate => candidate.IsExisting)
                .ThenBy(candidate => EffectiveCompletionCost(tier, candidate, existing))
                .ThenBy(candidate => candidate.Offer.ProductId)
                .Take(CandidatePoolSize)
        ];
    }

    private static long EffectiveCompletionCost(
        DiscountCartonVolumeTier tier,
        Candidate candidate,
        Candidate[] existing)
    {
        int? needed = NeededQuantity(tier, candidate, existing);
        int ceiling = candidate.Facts.MaxOrderQuantity > 0
            ? candidate.Facts.MaxOrderQuantity
            : candidate.CurrentQuantity + (Math.Max(1, candidate.Facts.PackSize) * 8);
        if (needed is int target && target > candidate.CurrentQuantity && target <= ceiling)
        {
            return checked((long)(target - candidate.CurrentQuantity) * NetUnitPrice(candidate));
        }

        int capacity = Math.Max(0, ceiling - candidate.CurrentQuantity);
        long fullCost = checked((long)Math.Max(1, capacity) * NetUnitPrice(candidate));
        return capacity <= 0 ? long.MaxValue : checked(fullCost + 1_000_000_000L);
    }

    private static CombinationState? Expand(
        DiscountCartonVolumeTier tier,
        Candidate[] pool,
        Candidate[] existing,
        CombinationState state,
        int index)
    {
        Candidate candidate = pool[index];
        Candidate[] adjusted =
        [
            .. existing.Where(item => state.Indexes.All(selected => pool[selected].ItemId != item.ItemId)
                && item.ItemId != candidate.ItemId),
            .. state.Indexes.Select((selected, offset) => pool[selected] with { CurrentQuantity = state.Targets[offset] })
        ];
        int? needed = NeededQuantity(tier, candidate, adjusted);
        if (needed is null)
        {
            return null;
        }

        int ceiling = candidate.Facts.MaxOrderQuantity > 0
            ? candidate.Facts.MaxOrderQuantity
            : candidate.CurrentQuantity + (Math.Max(1, candidate.Facts.PackSize) * 8);
        int requested = Math.Min(ceiling, Math.Max(candidate.CurrentQuantity + Math.Max(1, candidate.Facts.PackSize), needed.Value));
        int target = DiscountSuggestionTargetPolicy.Resolve(
            candidate.IsExisting,
            candidate.CurrentQuantity,
            candidate.Quantity,
            requested,
            candidate.Facts.PackSize,
            candidate.Facts.MaxOrderQuantity);
        if (target <= candidate.CurrentQuantity)
        {
            return null;
        }

        long cost = checked(state.Cost + ((long)(target - candidate.CurrentQuantity) * NetUnitPrice(candidate)));
        return new CombinationState([.. state.Indexes, index], [.. state.Targets, target], cost);
    }

    private static bool CombinationReaches(
        DiscountCartonVolumeTier tier,
        Candidate[] existing,
        Candidate[] pool,
        CombinationState state)
    {
        if (state.Targets.Length == 0)
        {
            return false;
        }

        HashSet<Guid> changed = [.. state.Indexes.Select(index => pool[index].ItemId)];
        Candidate[] adjusted =
        [
            .. existing.Where(item => !changed.Contains(item.ItemId)),
            .. state.Indexes.Select((index, offset) => pool[index] with { CurrentQuantity = state.Targets[offset] })
        ];
        return PurchaseSatisfied(tier, adjusted) && DistinctSatisfied(tier, adjusted);
    }

    private static bool IsDominated(ComboTargetPlan plan, IEnumerable<ComboTargetPlan> others)
    {
        long cost = PairCost(plan);
        HashSet<Guid> products = [.. plan.Targets.Select(target => target.Candidate.Offer.ProductId)];
        return others.Any(other =>
            !ReferenceEquals(other, plan)
            && PairCost(other) < cost
            && other.Targets.All(target => products.Contains(target.Candidate.Offer.ProductId)));
    }

    private sealed record CombinationState(int[] Indexes, int[] Targets, long Cost)
    {
        public int LastIndex => Indexes.Length == 0 ? -1 : Indexes[^1];
    }

    private static CandidateTargetPlan PlanTarget(
        Candidate candidate,
        int target,
        DiscountCartonVolumeCandidate scheme,
        DiscountCartonVolumeTier tier,
        Candidate[] existing)
    {
        bool percent = string.Equals(tier.RewardKind, "Percent", StringComparison.OrdinalIgnoreCase)
            || tier.RewardKind is null && scheme.IsPercentReward;
        decimal? tierPercent = percent ? tier.Value : null;
        long? tierFixed = percent || string.Equals(tier.RewardKind, "GiftChoice", StringComparison.OrdinalIgnoreCase)
            ? null
            : checked((long)decimal.Round(tier.Value, 0, MidpointRounding.AwayFromZero));
        return new CandidateTargetPlan(
            candidate,
            target,
            scheme.DiscountId,
            scheme.Name,
            CurrentShare(tier, existing),
            tier.MinQuantity,
            tierPercent,
            tierFixed,
            tier.TierId == Guid.Empty ? null : tier.TierId,
            tier.CalculationBasis,
            tier.RewardKind,
            tier.MinDistinctProducts,
            tier.MaxDistinctProducts);
    }

    private static long PairCost(ComboTargetPlan plan) =>
        plan.Targets.Sum(target => checked(
            (long)(target.TargetQuantity - target.Candidate.CurrentQuantity)
            * NetUnitPrice(target.Candidate)));

    private static bool HasOpenCondition(DiscountCartonVolumeTier tier) =>
        MinPieces(tier) is > 0
        || MaxPieces(tier) is > 0
        || MinCartons(tier) is > 0
        || MaxCartons(tier) is > 0
        || MinAmount(tier) is > 0
        || MaxAmount(tier) is > 0
        || tier.MinDistinctProducts is > 0
        || tier.MaxDistinctProducts is > 0
        || (tier.Products ?? []).Any(product =>
            product.IsRequired || product.MinQuantity is not null || product.MaxQuantity is not null);

    private static int DistinctCount(IEnumerable<Candidate> lines) =>
        lines.Where(item => item.CurrentQuantity > 0)
            .Select(item => item.Offer.ProductId)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Count();

    private static bool DistinctSatisfied(DiscountCartonVolumeTier tier, IReadOnlyList<Candidate> eligible)
    {
        int distinct = DistinctCount(eligible);
        return (tier.MinDistinctProducts is not int min || distinct >= min)
            && (tier.MaxDistinctProducts is not int max || distinct <= max);
    }

    private static bool PurchaseSatisfied(DiscountCartonVolumeTier tier, Candidate[] eligible)
    {
        if (eligible.Length == 0)
        {
            return false;
        }

        if (MinPieces(tier) is int minPieces
            && eligible.Sum(item => item.CurrentQuantity) < minPieces)
        {
            return false;
        }

        if (MaxPieces(tier) is int maxPieces
            && eligible.Sum(item => item.CurrentQuantity) > maxPieces)
        {
            return false;
        }

        if (MinCartons(tier) is not null || MaxCartons(tier) is not null)
        {
            if (eligible.Any(item => item.Facts.PiecesPerCarton <= 0))
            {
                return false;
            }

            (BigInteger numerator, BigInteger denominator) = PositiveFractionMath.Sum(
                eligible.Select(item => (item.CurrentQuantity, item.Facts.PiecesPerCarton)));
            if (MinCartons(tier) is decimal minCartons
                && PositiveFractionMath.Compare(numerator, denominator, minCartons) < 0)
            {
                return false;
            }

            if (MaxCartons(tier) is decimal maxCartons
                && PositiveFractionMath.Compare(numerator, denominator, maxCartons) > 0)
            {
                return false;
            }
        }

        decimal amount = eligible.Sum(item => (decimal)item.CurrentQuantity * NetUnitPrice(item));
        if (MinAmount(tier) is decimal minAmount && amount < minAmount)
        {
            return false;
        }

        if (MaxAmount(tier) is decimal maxAmount && amount > maxAmount)
        {
            return false;
        }

        return true;
    }

    private static Candidate[] Qualified(
        DiscountCartonVolumeTier tier,
        Candidate[] scoped,
        bool existingOnly)
    {
        HashSet<Guid> products = [.. tier.ProductIds ?? []];
        return
        [
            .. scoped.Where(item =>
                (!existingOnly || item.IsExisting)
                && products.Contains(item.Offer.ProductId)
                && ProductQualifies(tier, item))
        ];
    }

    private static bool RequiredProductsSatisfied(DiscountCartonVolumeTier tier, Candidate[] scoped)
    {
        foreach (DiscountCartonVolumeTierProduct product in (tier.Products ?? []).Where(item => item.IsRequired))
        {
            Candidate? line = scoped.FirstOrDefault(item =>
                item.IsExisting && item.Offer.ProductId == product.ProductId);
            if (line is null || !ProductQualifies(tier, line))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ProductQualifies(DiscountCartonVolumeTier tier, Candidate candidate)
    {
        if (candidate.CurrentQuantity <= 0)
        {
            return false;
        }

        DiscountCartonVolumeTierProduct? condition = ProductCondition(tier, candidate.Offer.ProductId);
        if (condition is null)
        {
            return true;
        }

        if (condition.MinQuantity is int min && candidate.CurrentQuantity < min)
        {
            return false;
        }

        if (condition.MaxQuantity is int max && candidate.CurrentQuantity > max)
        {
            return false;
        }

        return true;
    }

    private static DiscountCartonVolumeTierProduct? ProductCondition(
        DiscountCartonVolumeTier tier,
        Guid productId) =>
        (tier.Products ?? []).FirstOrDefault(item => item.ProductId == productId);

    private static bool LegacyCarton(DiscountCartonVolumeTier tier) =>
        string.Equals(tier.CalculationBasis, "Carton", StringComparison.OrdinalIgnoreCase);

    private static bool LegacyAmount(DiscountCartonVolumeTier tier) =>
        string.Equals(tier.CalculationBasis, "Amount", StringComparison.OrdinalIgnoreCase)
        || string.Equals(tier.CalculationBasis, "Rial", StringComparison.OrdinalIgnoreCase);

    private static int? MinPieces(DiscountCartonVolumeTier tier)
    {
        if (LegacyCarton(tier) || LegacyAmount(tier))
        {
            return null;
        }

        return tier.MinQuantity is decimal value ? (int)decimal.Truncate(value) : null;
    }

    private static int? MaxPieces(DiscountCartonVolumeTier tier)
    {
        if (LegacyCarton(tier) || LegacyAmount(tier))
        {
            return null;
        }

        return tier.MaxQuantity is decimal value ? (int)decimal.Truncate(value) : null;
    }

    private static decimal? MinCartons(DiscountCartonVolumeTier tier) =>
        tier.MinCartons ?? (LegacyCarton(tier) ? tier.MinQuantity : null);

    private static decimal? MaxCartons(DiscountCartonVolumeTier tier) =>
        tier.MaxCartons ?? (LegacyCarton(tier) ? tier.MaxQuantity : null);

    private static decimal? MinAmount(DiscountCartonVolumeTier tier)
    {
        if (tier.MinAmount > 0)
        {
            return tier.MinAmount;
        }

        return LegacyAmount(tier) ? tier.MinQuantity : null;
    }

    private static decimal? MaxAmount(DiscountCartonVolumeTier tier) =>
        tier.MaxAmount ?? (LegacyAmount(tier) ? tier.MaxQuantity : null);

    private static long NetUnitPrice(Candidate candidate) =>
        TaxInclusivePricing.NetMinorUnits(candidate.UnitPriceMinorUnits, candidate.Facts.TaxPercent);
}
