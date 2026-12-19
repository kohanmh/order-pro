using System.Numerics;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal static class SuggestionTargetCalculator
{
    internal static CandidateTargetPlan[] MergeTargetPlans(
        IReadOnlyList<CandidateTargetPlan> previewPlans,
        IReadOnlyList<CandidateTargetPlan> cartonPlans,
        IReadOnlyList<CandidateTargetPlan>? piecePlans = null,
        IReadOnlyList<CandidateTargetPlan>? rialPlans = null)
    {
        return previewPlans
            .Concat(cartonPlans)
            .Concat(piecePlans ?? [])
            .Concat(rialPlans ?? [])
            .Where(plan => plan.TargetQuantity > plan.Candidate.CurrentQuantity)
            .GroupBy(plan => new
            {
                plan.Candidate.ItemId,
                plan.TargetQuantity,
                plan.CartonDiscountId
            })
            .Select(group => group
                .OrderByDescending(plan => plan.CartonDiscountId.HasValue)
                .First())
            .OrderBy(plan => plan.TargetQuantity)
            .ThenBy(plan => plan.Candidate.ItemId)
            .ToArray();
    }

    internal static CandidateTargetPlan[] BuildCartonVolumeTargetPlans(
        IReadOnlyList<DiscountCartonVolumeCandidate> cartonCandidates,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        if (cartonCandidates.Count == 0)
        {
            return [];
        }

        var plans = new List<CandidateTargetPlan>();
        IEnumerable<IGrouping<(Guid VendorId, Guid VendorBranchId), Candidate>> scopes = candidates
            .Where(candidate => vendorBranchId is not Guid branch || candidate.Offer.VendorBranchId == branch)
            .GroupBy(candidate => (candidate.Offer.VendorId, candidate.Offer.VendorBranchId));
        foreach (IGrouping<(Guid VendorId, Guid VendorBranchId), Candidate> scope in scopes)
        {
            foreach (DiscountCartonVolumeCandidate scheme in cartonCandidates)
            {
                Candidate[] scoped =
                [
                    .. scope.Where(candidate => scheme.ProductIds.Count == 0
                        || scheme.ProductIds.Contains(candidate.Offer.ProductId))
                ];
                if (scoped.Length > 0)
                {
                    AddCartonVolumeTargetPlans(plans, scheme, scoped, allowedProductIds);
                }
            }
        }

        return plans
            .GroupBy(plan => new
            {
                plan.Candidate.ItemId,
                plan.TargetQuantity,
                plan.CartonDiscountId
            })
            .Select(group => group.First())
            .OrderBy(plan => plan.TargetQuantity)
            .ThenBy(plan => plan.Candidate.ItemId)
            .ToArray();
    }

    internal static CandidateTargetPlan[] BuildPieceVolumeTargetPlans(
        IReadOnlyList<DiscountCartonVolumeCandidate> pieceCandidates,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId,
        IReadOnlySet<Guid>? allowedProductIds) =>
        BuildScalarVolumeTargetPlans(
            pieceCandidates,
            candidates,
            vendorBranchId,
            allowedProductIds,
            rial: false);

    internal static CandidateTargetPlan[] BuildRialVolumeTargetPlans(
        IReadOnlyList<DiscountCartonVolumeCandidate> rialCandidates,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId,
        IReadOnlySet<Guid>? allowedProductIds) =>
        BuildScalarVolumeTargetPlans(
            rialCandidates,
            candidates,
            vendorBranchId,
            allowedProductIds,
            rial: true);

    private static CandidateTargetPlan[] BuildScalarVolumeTargetPlans(
        IReadOnlyList<DiscountCartonVolumeCandidate> volumeCandidates,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId,
        IReadOnlySet<Guid>? allowedProductIds,
        bool rial)
    {
        if (volumeCandidates.Count == 0)
        {
            return [];
        }

        var plans = new List<CandidateTargetPlan>();
        IEnumerable<IGrouping<(Guid VendorId, Guid VendorBranchId), Candidate>> scopes = candidates
            .Where(candidate => vendorBranchId is not Guid branch || candidate.Offer.VendorBranchId == branch)
            .GroupBy(candidate => (candidate.Offer.VendorId, candidate.Offer.VendorBranchId));
        foreach (IGrouping<(Guid VendorId, Guid VendorBranchId), Candidate> scope in scopes)
        {
            foreach (DiscountCartonVolumeCandidate scheme in volumeCandidates)
            {
                Candidate[] scoped =
                [
                    .. scope.Where(candidate => scheme.ProductIds.Count == 0
                        || scheme.ProductIds.Contains(candidate.Offer.ProductId))
                ];
                if (scoped.Length == 0)
                {
                    continue;
                }

                Candidate[] existing = [.. scoped.Where(candidate => candidate.IsExisting)];
                decimal currentShare = rial
                    ? existing.Sum(item => (decimal)item.CurrentQuantity * NetUnitPrice(item))
                    : existing.Sum(item => (decimal)item.CurrentQuantity);
                DiscountCartonVolumeTier[] nextTiers = scheme.Tiers
                    .Where(tier => TierThreshold(tier, rial) is decimal threshold && threshold > currentShare)
                    .OrderBy(tier => TierThreshold(tier, rial))
                    .ThenBy(tier => tier.MinAmount)
                    .ToArray();
                foreach (DiscountCartonVolumeTier nextTier in nextTiers)
                {
                    if (TierThreshold(nextTier, rial) is not decimal targetShare)
                    {
                        continue;
                    }

                    foreach (Candidate candidate in scoped)
                    {
                        if (allowedProductIds is not null
                            && !allowedProductIds.Contains(candidate.Offer.ProductId))
                        {
                            continue;
                        }

                        decimal otherShare = rial
                            ? existing.Where(item => item.ItemId != candidate.ItemId)
                                .Sum(item => (decimal)item.CurrentQuantity * NetUnitPrice(item))
                            : existing.Where(item => item.ItemId != candidate.ItemId)
                                .Sum(item => (decimal)item.CurrentQuantity);
                        int? needed = UnitsToReach(rial, candidate, otherShare, targetShare);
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
                        if (target <= candidate.CurrentQuantity)
                        {
                            continue;
                        }

                        decimal reached = otherShare + (rial
                            ? (decimal)target * NetUnitPrice(candidate)
                            : target);
                        decimal? maxShare = nextTier.MaxQuantity;
                        if (reached < targetShare
                            || maxShare is decimal max && reached > max)
                        {
                            continue;
                        }

                        decimal? tierPercent = scheme.IsPercentReward ? nextTier.Value : null;
                        long? tierFixedAmount = scheme.IsPercentReward
                            ? null
                            : checked((long)decimal.Round(nextTier.Value, 0, MidpointRounding.AwayFromZero));
                        plans.Add(new CandidateTargetPlan(
                            candidate,
                            target,
                            scheme.DiscountId,
                            scheme.Name,
                            currentShare,
                            targetShare,
                            tierPercent,
                            tierFixedAmount));
                    }
                }
            }
        }

        return plans
            .GroupBy(plan => new
            {
                plan.Candidate.ItemId,
                plan.TargetQuantity,
                plan.CartonDiscountId
            })
            .Select(group => group.First())
            .OrderBy(plan => plan.TargetQuantity)
            .ThenBy(plan => plan.Candidate.ItemId)
            .ToArray();
    }

    private static decimal? TierThreshold(DiscountCartonVolumeTier tier, bool rial)
    {
        if (rial)
        {
            decimal threshold = tier.MinQuantity ?? tier.MinAmount;
            return threshold > 0 ? threshold : null;
        }

        return tier.MinQuantity is > 0 ? tier.MinQuantity : null;
    }

    private static int? UnitsToReach(bool rial, Candidate candidate, decimal otherShare, decimal targetShare)
    {
        decimal remaining = targetShare - otherShare;
        if (remaining <= 0)
        {
            return candidate.CurrentQuantity;
        }

        if (!rial)
        {
            return remaining > int.MaxValue ? null : (int)decimal.Ceiling(remaining);
        }

        long unit = NetUnitPrice(candidate);
        if (unit <= 0)
        {
            return null;
        }

        decimal pieces = decimal.Ceiling(remaining / unit);
        return pieces > int.MaxValue ? null : (int)pieces;
    }

    private static long NetUnitPrice(Candidate candidate) =>
        TaxInclusivePricing.NetMinorUnits(candidate.UnitPriceMinorUnits, candidate.Facts.TaxPercent);

    private static void AddCartonVolumeTargetPlans(
        List<CandidateTargetPlan> plans,
        DiscountCartonVolumeCandidate scheme,
        Candidate[] scoped,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        Candidate[] existing = [.. scoped.Where(candidate => candidate.IsExisting)];
        (BigInteger shareNum, BigInteger shareDen) = PositiveFractionMath.Sum(
            existing.Select(item => (item.CurrentQuantity, item.Facts.PiecesPerCarton)));

        DiscountCartonVolumeTier[] nextTiers = scheme.Tiers
            .Where(tier => tier.MinQuantity is > 0
                && PositiveFractionMath.Compare(shareNum, shareDen, tier.MinQuantity.Value) < 0)
            .OrderBy(tier => tier.MinQuantity)
            .ThenBy(tier => tier.MinAmount)
            .ToArray();

        decimal currentShare = PositiveFractionMath.ToDisplayDecimal(shareNum, shareDen, 1000);
        foreach (DiscountCartonVolumeTier nextTier in nextTiers)
        {
            if (nextTier.MinQuantity is not decimal targetShare)
            {
                continue;
            }

            foreach (Candidate candidate in scoped)
            {
                int piecesPerCarton = candidate.Facts.PiecesPerCarton;
                if (piecesPerCarton <= 0
                    || allowedProductIds is not null && !allowedProductIds.Contains(candidate.Offer.ProductId))
                {
                    continue;
                }

                // Keep all reachable tiers until the final quote and stock
                // validation. A higher tier must not discard a nearer one.
                (BigInteger otherNum, BigInteger otherDen) = PositiveFractionMath.Sum(
                    existing.Where(item => item.ItemId != candidate.ItemId)
                        .Select(item => (item.CurrentQuantity, item.Facts.PiecesPerCarton)));
                int? piecesNeeded = PositiveFractionMath.UnitsToReachMinimum(
                    otherNum, otherDen, targetShare, piecesPerCarton);
                if (piecesNeeded is null || piecesNeeded.Value <= candidate.CurrentQuantity)
                {
                    continue;
                }

                int target = DiscountSuggestionTargetPolicy.Resolve(
                    candidate.IsExisting,
                    candidate.CurrentQuantity,
                    candidate.Quantity,
                    Math.Max(candidate.Quantity, piecesNeeded.Value),
                    candidate.Facts.PackSize,
                    candidate.Facts.MaxOrderQuantity);
                if (target <= candidate.CurrentQuantity)
                {
                    continue;
                }

                PositiveFractionMath.Add(ref otherNum, ref otherDen, target, piecesPerCarton);
                if (PositiveFractionMath.Compare(otherNum, otherDen, targetShare) < 0
                    || nextTier.MaxQuantity is decimal maxShare
                        && PositiveFractionMath.Compare(otherNum, otherDen, maxShare) > 0)
                {
                    continue;
                }

                decimal? tierPercent = scheme.IsPercentReward ? nextTier.Value : null;
                long? tierFixedAmount = scheme.IsPercentReward
                    ? null
                    : checked((long)decimal.Round(nextTier.Value, 0, MidpointRounding.AwayFromZero));
                plans.Add(new CandidateTargetPlan(
                    candidate,
                    target,
                    scheme.DiscountId,
                    scheme.Name,
                    currentShare,
                    targetShare,
                    tierPercent,
                    tierFixedAmount));
            }
        }
    }

    internal static ComboTargetPlan[] BuildComboTargetPlans(
        IReadOnlyList<DiscountComboCandidate> comboCandidates,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId = null,
        IReadOnlySet<Guid>? allowedProductIds = null)
    {
        var candidatesByProductId = candidates
            .GroupBy(candidate => candidate.Offer.ProductId)
            .ToDictionary(group => group.Key, group => group.First());
        var plans = new List<ComboTargetPlan>();
        foreach (DiscountComboCandidate combo in comboCandidates)
        {
            if (combo.MinimumDistinctProducts.HasValue)
            {
                plans.AddRange(BuildConditionalComboPlans(combo, candidates, vendorBranchId, allowedProductIds));
                continue;
            }

            var targets = new List<CandidateTargetPlan>(combo.Products.Count);
            bool valid = true;
            bool changed = false;
            foreach (DiscountComboProductRequirement requirement in combo.Products)
            {
                if (!candidatesByProductId.TryGetValue(requirement.ProductId, out Candidate? candidate))
                {
                    if (!requirement.IsRequired)
                    {
                        continue;
                    }

                    valid = false;
                    break;
                }

                int targetQuantity = requirement.Quantity;
                if (targetQuantity == 0)
                {
                    targetQuantity = candidate.CurrentQuantity > 0
                        ? candidate.CurrentQuantity
                        : candidate.Quantity;
                }
                if (targetQuantity < candidate.CurrentQuantity
                    || targetQuantity <= 0
                    || candidate.Facts.MaxOrderQuantity > 0
                        && targetQuantity > candidate.Facts.MaxOrderQuantity)
                {
                    valid = false;
                    break;
                }

                if (targetQuantity != candidate.CurrentQuantity
                    && vendorBranchId is Guid branch
                    && candidate.Offer.VendorBranchId != branch)
                {
                    valid = false;
                    break;
                }
                if (targetQuantity != candidate.CurrentQuantity
                    && allowedProductIds is not null
                    && !allowedProductIds.Contains(candidate.Offer.ProductId))
                {
                    valid = false;
                    break;
                }
                changed |= targetQuantity != candidate.CurrentQuantity;
                targets.Add(new CandidateTargetPlan(candidate, targetQuantity));
            }

            if (valid && changed && targets.Count > 0)
            {
                plans.Add(new ComboTargetPlan(combo.DiscountId, combo.Name, targets));
            }
        }

        return plans.ToArray();
    }

    private static IEnumerable<ComboTargetPlan> BuildConditionalComboPlans(
        DiscountComboCandidate combo,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        ILookup<Guid, Candidate> candidatesByProduct = candidates.ToLookup(candidate => candidate.Offer.ProductId);
        Guid[] branches = vendorBranchId is Guid branch
            ? [branch]
            : [.. candidates.Select(candidate => candidate.Offer.VendorBranchId).Distinct()];
        foreach (Guid branchId in branches)
        {
            var requiredTargets = new List<CandidateTargetPlan>();
            var optionalTargets = new List<CandidateTargetPlan>();
            int present = 0;
            bool missingRequired = false;
            foreach (DiscountComboProductRequirement product in combo.Products)
            {
                IEnumerable<Candidate> productCandidates = candidatesByProduct[product.ProductId];
                long actual = productCandidates.Sum(candidate => (long)candidate.CurrentQuantity);
                if (actual == product.Quantity || !product.IsExact && actual > product.Quantity)
                {
                    present++;
                    continue;
                }

                CandidateTargetPlan? target = actual < product.Quantity
                    && (allowedProductIds is null || allowedProductIds.Contains(product.ProductId))
                    ? FindComboPurchaseTarget(product, productCandidates, actual, branchId)
                    : null;
                if (product.IsRequired && target is null)
                {
                    missingRequired = true;
                    break;
                }

                if (target is not null)
                {
                    (product.IsRequired ? requiredTargets : optionalTargets).Add(target);
                }
            }

            int afterRequired = present + requiredTargets.Count;
            int needed = Math.Max(0, combo.MinimumDistinctProducts.GetValueOrDefault() - afterRequired);
            if (missingRequired || afterRequired > combo.MaximumDistinctProducts.GetValueOrDefault(int.MaxValue)
                || needed > optionalTargets.Count || needed == 0 && requiredTargets.Count == 0)
            {
                continue;
            }

            CandidateTargetPlan[] orderedOptional = optionalTargets
                .OrderBy(item => (decimal)item.Candidate.UnitPriceMinorUnits * (item.TargetQuantity - item.Candidate.CurrentQuantity))
                .ThenBy(item => item.Candidate.Offer.ProductId)
                .ToArray();
            // Quote and check stock for alternatives in the existing batches.
            int variantCount = needed == 0 ? 1 : Math.Min(orderedOptional.Length, 8);
            for (int offset = 0; offset < variantCount; offset++)
            {
                CandidateTargetPlan[] changes =
                [
                    .. requiredTargets,
                    .. Enumerable.Range(offset, needed).Select(index => orderedOptional[index % orderedOptional.Length])
                ];
                yield return new ComboTargetPlan(combo.DiscountId, combo.Name, changes, Guid.NewGuid());
            }
        }
    }

    private static CandidateTargetPlan? FindComboPurchaseTarget(
        DiscountComboProductRequirement product,
        IEnumerable<Candidate> candidates,
        long actual,
        Guid branchId)
    {
        foreach (Candidate candidate in candidates.Where(item => item.Offer.VendorBranchId == branchId)
            .OrderByDescending(item => item.IsExisting).ThenBy(item => item.Offer.VendorProductId))
        {
            long exactTarget = candidate.CurrentQuantity + (long)product.Quantity - actual;
            if (exactTarget > int.MaxValue)
            {
                continue;
            }

            int minimum = CartPricing.EffectiveMinimumQuantity(candidate.Facts, candidate.Offer);
            int target = product.IsExact
                ? (int)exactTarget
                : DiscountSuggestionTargetPolicy.Resolve(
                    candidate.IsExisting, candidate.CurrentQuantity, candidate.Quantity, Math.Max((int)exactTarget, minimum),
                    candidate.Facts.PackSize, candidate.Facts.MaxOrderQuantity);
            if (target >= exactTarget && CartPricing.ValidateQuantity(candidate.Facts, candidate.Offer, target).IsSuccess)
            {
                return new CandidateTargetPlan(candidate, target);
            }
        }

        return null;
    }
}
