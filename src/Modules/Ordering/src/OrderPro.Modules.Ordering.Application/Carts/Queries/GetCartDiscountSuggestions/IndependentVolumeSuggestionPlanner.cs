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
            && tier.ProductIds is { Count: > 0 }
            && !string.IsNullOrWhiteSpace(tier.CalculationBasis));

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
        HashSet<Guid> products = [.. tier.ProductIds ?? []];
        Candidate[] eligible =
        [
            .. scoped.Where(item => item.IsExisting
                && products.Contains(item.Offer.ProductId)
                && (!IsCarton(tier) || item.Facts.PiecesPerCarton > 0))
        ];
        if (eligible.Length == 0 || !PurchaseSatisfied(tier, eligible) || !DistinctSatisfied(tier, eligible))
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
                && (!IsCarton(tier) || candidate.Facts.PiecesPerCarton > 0))
        ];
        Candidate[] tierCandidates =
        [
            .. tierScope.Where(candidate =>
                allowedProductIds is null || allowedProductIds.Contains(candidate.Offer.ProductId))
        ];
        Candidate[] existing = [.. tierScope.Where(candidate => candidate.IsExisting)];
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
            if (needed is null && (IsNone(tier) || purchaseMet && distinctMissing))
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
        if (IsNone(tier) || tier.MinQuantity is not decimal minimum)
        {
            return candidate.IsExisting ? candidate.CurrentQuantity : Math.Max(candidate.Quantity, 1);
        }

        if (IsCarton(tier))
        {
            if (candidate.Facts.PiecesPerCarton <= 0)
            {
                return null;
            }

            (BigInteger numerator, BigInteger denominator) = PositiveFractionMath.Sum(
                existing.Where(item => item.ItemId != candidate.ItemId && item.Facts.PiecesPerCarton > 0)
                    .Select(item => (item.CurrentQuantity, item.Facts.PiecesPerCarton)));
            return PositiveFractionMath.UnitsToReachMinimum(
                numerator,
                denominator,
                minimum,
                candidate.Facts.PiecesPerCarton);
        }

        if (IsAmount(tier))
        {
            decimal other = existing
                .Where(item => item.ItemId != candidate.ItemId)
                .Sum(item => (decimal)item.CurrentQuantity * NetUnitPrice(item));
            decimal remaining = minimum - other;
            long unit = NetUnitPrice(candidate);
            if (unit <= 0)
            {
                return null;
            }

            if (remaining <= 0)
            {
                return candidate.CurrentQuantity;
            }

            decimal pieces = decimal.Ceiling(remaining / unit);
            return pieces > int.MaxValue ? null : (int)pieces;
        }

        decimal otherUnits = existing
            .Where(item => item.ItemId != candidate.ItemId)
            .Sum(item => (decimal)item.CurrentQuantity);
        decimal missing = minimum - otherUnits;
        if (missing <= 0)
        {
            return candidate.CurrentQuantity;
        }

        return missing > int.MaxValue ? null : (int)decimal.Ceiling(missing);
    }

    private static decimal? CurrentShare(DiscountCartonVolumeTier tier, Candidate[] existing)
    {
        if (!IsCarton(tier))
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
                && (!IsCarton(tier) || candidate.Facts.PiecesPerCarton > 0)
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
        tier.MinQuantity is > 0
        || IsNone(tier)
        || tier.MinDistinctProducts is > 0
        || tier.MaxDistinctProducts is > 0;

    private static bool IsNone(DiscountCartonVolumeTier tier) =>
        string.Equals(tier.CalculationBasis, "None", StringComparison.OrdinalIgnoreCase);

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
        if (IsNone(tier) || tier.MinQuantity is not decimal minimum)
        {
            return eligible.Length > 0;
        }

        if (IsCarton(tier))
        {
            (BigInteger numerator, BigInteger denominator) = PositiveFractionMath.Sum(
                eligible.Select(item => (item.CurrentQuantity, item.Facts.PiecesPerCarton)));
            return PositiveFractionMath.Compare(numerator, denominator, minimum) >= 0
                && (tier.MaxQuantity is not decimal max
                    || PositiveFractionMath.Compare(numerator, denominator, max) <= 0);
        }

        decimal current = IsAmount(tier)
            ? eligible.Sum(item => (decimal)item.CurrentQuantity * NetUnitPrice(item))
            : eligible.Sum(item => (decimal)item.CurrentQuantity);
        return current >= minimum && (tier.MaxQuantity is not decimal ceiling || current <= ceiling);
    }

    private static bool IsCarton(DiscountCartonVolumeTier tier) =>
        string.Equals(tier.CalculationBasis, "Carton", StringComparison.OrdinalIgnoreCase);

    private static bool IsAmount(DiscountCartonVolumeTier tier) =>
        string.Equals(tier.CalculationBasis, "Amount", StringComparison.OrdinalIgnoreCase)
        || string.Equals(tier.CalculationBasis, "Rial", StringComparison.OrdinalIgnoreCase);

    private static long NetUnitPrice(Candidate candidate) =>
        TaxInclusivePricing.NetMinorUnits(candidate.UnitPriceMinorUnits, candidate.Facts.TaxPercent);
}
