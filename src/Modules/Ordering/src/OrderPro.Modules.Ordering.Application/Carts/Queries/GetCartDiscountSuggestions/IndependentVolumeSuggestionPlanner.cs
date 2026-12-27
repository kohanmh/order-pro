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
                    .Where(tier => tier.TierOrder > winnerOrder && tier.MinQuantity is > 0)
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
        if (eligible.Length == 0 || tier.MinQuantity is not decimal minimum)
        {
            return false;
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
        foreach (Candidate candidate in tierCandidates)
        {
            int? needed = NeededQuantity(tier, candidate, existing);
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
                tierFixed));
        }
    }

    private static int? NeededQuantity(
        DiscountCartonVolumeTier tier,
        Candidate candidate,
        Candidate[] existing)
    {
        if (tier.MinQuantity is not decimal minimum)
        {
            return null;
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
        if (tier.MinQuantity is not decimal minimum)
        {
            return false;
        }

        if (IsCarton(tier))
        {
            if (candidate.Facts.PiecesPerCarton <= 0)
            {
                return false;
            }

            (BigInteger numerator, BigInteger denominator) = PositiveFractionMath.Sum(
                existing.Where(item => item.ItemId != candidate.ItemId && item.Facts.PiecesPerCarton > 0)
                    .Select(item => (item.CurrentQuantity, item.Facts.PiecesPerCarton)));
            PositiveFractionMath.Add(ref numerator, ref denominator, target, candidate.Facts.PiecesPerCarton);
            return PositiveFractionMath.Compare(numerator, denominator, minimum) >= 0
                && (tier.MaxQuantity is not decimal max
                    || PositiveFractionMath.Compare(numerator, denominator, max) <= 0);
        }

        decimal other = IsAmount(tier)
            ? existing.Where(item => item.ItemId != candidate.ItemId)
                .Sum(item => (decimal)item.CurrentQuantity * NetUnitPrice(item))
            : existing.Where(item => item.ItemId != candidate.ItemId)
                .Sum(item => (decimal)item.CurrentQuantity);
        decimal reached = other + (IsAmount(tier)
            ? (decimal)target * NetUnitPrice(candidate)
            : target);
        return reached >= minimum && (tier.MaxQuantity is not decimal ceiling || reached <= ceiling);
    }

    private static bool IsCarton(DiscountCartonVolumeTier tier) =>
        string.Equals(tier.CalculationBasis, "Carton", StringComparison.OrdinalIgnoreCase);

    private static bool IsAmount(DiscountCartonVolumeTier tier) =>
        string.Equals(tier.CalculationBasis, "Amount", StringComparison.OrdinalIgnoreCase)
        || string.Equals(tier.CalculationBasis, "Rial", StringComparison.OrdinalIgnoreCase);

    private static long NetUnitPrice(Candidate candidate) =>
        TaxInclusivePricing.NetMinorUnits(candidate.UnitPriceMinorUnits, candidate.Facts.TaxPercent);
}
