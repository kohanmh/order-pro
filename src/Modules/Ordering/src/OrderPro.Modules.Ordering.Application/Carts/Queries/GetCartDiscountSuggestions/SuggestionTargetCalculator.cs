using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal static class SuggestionTargetCalculator
{
    internal static CandidateTargetPlan[] MergeTargetPlans(
        IReadOnlyList<CandidateTargetPlan> previewPlans,
        IReadOnlyList<CandidateTargetPlan> volumePlans)
    {
        return previewPlans
            .Concat(volumePlans)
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
