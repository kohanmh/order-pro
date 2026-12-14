using System.Numerics;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class LadderProgressPolicy
{
    public static LadderProgress? Calculate(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        int cartPieces,
        int piecesPerCarton,
        long eligibleAmountMinorUnits = 0)
    {
        if (discount.Category != DiscountCategory.Volume)
        {
            return null;
        }

        if (VolumeQuantityPolicy.IsCarton(discount))
        {
            return CalculateCarton(discount, tiers, cartPieces, piecesPerCarton, eligibleAmountMinorUnits);
        }

        int counted = cartPieces;
        string unit = VolumeQuantityPolicy.PersianUnit(discount);
        if (tiers.Count == 0)
        {
            if (discount.MinimumQuantity <= 0)
            {
                string reward = Reward(discount, discount.Value);
                return new LadderProgress(false, true, DiscountProgressMetrics.None, counted, unit, null, reward, 0, 100, reward);
            }

            bool active = counted >= discount.MinimumQuantity;
            int flatRemaining = Math.Max(0, discount.MinimumQuantity - counted);
            return new LadderProgress(
                true,
                active,
                DiscountProgressMetrics.Quantity,
                counted,
                unit,
                discount.MinimumQuantity,
                Reward(discount, discount.Value),
                flatRemaining,
                active ? 100 : Math.Min(99, counted * 100 / discount.MinimumQuantity),
                active ? Reward(discount, discount.Value) : string.Empty);
        }

        DiscountTier[] ordered = tiers.OrderBy(x => x.MinQuantity).ThenBy(x => x.Id).ToArray();
        DiscountTier? activeTier = VolumeQuantityPolicy.SelectTierFor(
            discount, ordered, counted, piecesPerCarton, eligibleAmountMinorUnits);
        DiscountTier? target = ordered.FirstOrDefault(x => x.MinQuantity > counted);
        if (target is null)
        {
            return new LadderProgress(
                true,
                activeTier is not null,
                DiscountProgressMetrics.Quantity,
                counted,
                unit,
                (int?)activeTier?.MinQuantity,
                string.Empty,
                0,
                100,
                activeTier is null ? string.Empty : VolumeQuantityPolicy.RewardText(activeTier));
        }

        int remaining = (int)Math.Max(0, (target.MinQuantity ?? 0) - counted);
        string targetReward = VolumeQuantityPolicy.RewardText(target);
        return new LadderProgress(
            true,
            activeTier is not null,
            DiscountProgressMetrics.Quantity,
            counted,
            unit,
            (int?)target.MinQuantity,
            targetReward,
            remaining,
            target.MinQuantity is decimal targetMinimum && counted >= targetMinimum
                ? 100
                : (int)Math.Min(99, counted * 100 / Math.Max(1, target.MinQuantity ?? 1)),
            activeTier is null ? string.Empty : VolumeQuantityPolicy.RewardText(activeTier),
            targetReward);
    }

    /// <summary>
    /// Carton progress for one product, expressed in orderable pieces: the counted and
    /// target quantities are pieces, and the target label shows the decimal carton bound.
    /// Unknown packaging cannot be measured, so no progress is shown for that product.
    /// </summary>
    private static LadderProgress? CalculateCarton(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        int cartPieces,
        int piecesPerCarton,
        long eligibleAmountMinorUnits)
    {
        int counted = Math.Max(0, cartPieces);
        if (piecesPerCarton <= 0)
        {
            return new LadderProgress(false, false, DiscountProgressMetrics.Quantity, counted, "عدد", null, string.Empty, 0, 0, string.Empty);
        }

        if (tiers.Count == 0)
        {
            string reward = Reward(discount, discount.Value);
            if (discount.MinimumQuantity <= 0)
            {
                return new LadderProgress(false, true, DiscountProgressMetrics.None, counted, "عدد", null, reward, 0, 100, reward);
            }

            long targetPieces = (long)discount.MinimumQuantity * piecesPerCarton;
            bool flatActive = VolumeQuantityPolicy.MeetsSchemeMinimum(discount, counted, piecesPerCarton);
            long flatRemaining = Math.Max(0, targetPieces - counted);
            int flatPercent = targetPieces <= 0
                ? 100
                : (int)Math.Min(99, counted * 100L / targetPieces);
            return new LadderProgress(
                true,
                flatActive,
                DiscountProgressMetrics.Quantity,
                counted,
                "عدد",
                targetPieces > int.MaxValue ? null : targetPieces,
                $"{discount.MinimumQuantity} {VolumeQuantityPolicy.PersianUnit(discount)}",
                flatRemaining > int.MaxValue ? int.MaxValue : flatRemaining,
                flatActive ? 100 : flatPercent,
                flatActive ? reward : string.Empty);
        }

        DiscountTier? activeTier = VolumeQuantityPolicy.SelectTierFor(
            discount, tiers, counted, piecesPerCarton, eligibleAmountMinorUnits);
        (DiscountTier Tier, int Pieces)[] reachable = tiers
            .Select(tier => (Tier: tier, Pieces: VolumeQuantityPolicy.FirstPiecesForTierMinimum(discount, tier, piecesPerCarton)))
            .Where(x => x.Pieces is > 0
                && x.Tier.QualifiesCarton(x.Pieces.GetValueOrDefault(), piecesPerCarton, eligibleAmountMinorUnits))
            .Select(x => (x.Tier, Pieces: x.Pieces.GetValueOrDefault()))
            .OrderBy(x => x.Pieces)
            .ThenBy(x => x.Tier.Id)
            .ToArray();
        (DiscountTier Tier, int Pieces) target = reachable.FirstOrDefault(x => x.Pieces > counted);
        string activeLabel = activeTier is null ? string.Empty : VolumeQuantityPolicy.RewardText(activeTier);
        if (target.Tier is null)
        {
            return new LadderProgress(
                true,
                activeTier is not null,
                DiscountProgressMetrics.Quantity,
                counted,
                "عدد",
                null,
                string.Empty,
                0,
                100,
                activeLabel);
        }

        int targetPiecesValue = target.Pieces;
        int remaining = Math.Max(0, targetPiecesValue - counted);
        decimal min = target.Tier.MinQuantity ?? 0;
        string targetReward = VolumeQuantityPolicy.RewardText(target.Tier);
        return new LadderProgress(
            true,
            activeTier is not null,
            DiscountProgressMetrics.Quantity,
            counted,
            "عدد",
            targetPiecesValue,
            $"از {min} {VolumeQuantityPolicy.PersianUnit(discount)}",
            remaining,
            Math.Min(99, (int)(counted * 100L / targetPiecesValue)),
            activeLabel,
            targetReward);
    }

    private static string Reward(Discount discount, decimal value) =>
        $"{value:0.##}{(discount.ValueKind == PromotionValueKind.Percent ? "٪" : " ریال")}";

    /// <summary>
    /// Shared carton-volume progress (percent or fixed) for every eligible product
    /// in one cart scope. Counted/target use milli-cartons so 0.33 of 1.00 carton
    /// renders without inventing pieces.
    /// </summary>
    public static LadderProgress? CalculateCartonAggregate(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        BigInteger shareNumerator,
        BigInteger shareDenominator,
        long eligibleAmountMinorUnits)
    {
        if (!VolumeQuantityPolicy.IsCarton(discount) || shareDenominator <= 0)
        {
            return new LadderProgress(
                false,
                false,
                DiscountProgressMetrics.CartonShare,
                0,
                VolumeQuantityPolicy.PersianUnit(discount),
                null,
                string.Empty,
                0,
                0,
                string.Empty);
        }

        long countedMilli = (long)PositiveFractionMath.RoundScaled(shareNumerator, shareDenominator, 1000);
        if (tiers.Count == 0)
        {
            string reward = Reward(discount, discount.Value);
            if (discount.MinimumQuantity <= 0)
            {
                return new LadderProgress(
                    false,
                    true,
                    DiscountProgressMetrics.None,
                    countedMilli,
                    VolumeQuantityPolicy.PersianUnit(discount),
                    null,
                    reward,
                    0,
                    100,
                    reward);
            }

            bool flatActive = VolumeQuantityPolicy.MeetsSchemeMinimumShare(
                discount,
                shareNumerator,
                shareDenominator);
            long targetMilli = (long)decimal.Round(discount.MinimumQuantity * 1000m, 0, MidpointRounding.AwayFromZero);
            return new LadderProgress(
                true,
                flatActive,
                DiscountProgressMetrics.CartonShare,
                countedMilli,
                VolumeQuantityPolicy.PersianUnit(discount),
                targetMilli,
                $"{discount.MinimumQuantity} {VolumeQuantityPolicy.PersianUnit(discount)}",
                flatActive ? 0 : Math.Max(1, targetMilli - countedMilli),
                flatActive ? 100 : CartonProgressPercent(shareNumerator, shareDenominator, discount.MinimumQuantity),
                flatActive ? reward : string.Empty);
        }

        DiscountTier? activeTier = VolumeQuantityPolicy.SelectTierForCartonShare(
            discount,
            tiers,
            shareNumerator,
            shareDenominator,
            eligibleAmountMinorUnits);
        DiscountTier? next = tiers
            .Where(tier =>
                !tier.QualifiesCartonShare(shareNumerator, shareDenominator, eligibleAmountMinorUnits)
                && tier.MinQuantity is > 0
                && (tier.MaxQuantity is not decimal maximum
                    || PositiveFractionMath.Compare(shareNumerator, shareDenominator, maximum) <= 0))
            .OrderBy(tier => tier.EffectiveMinimum)
            .ThenBy(tier => tier.Id)
            .FirstOrDefault();
        string activeLabel = activeTier is null ? string.Empty : VolumeQuantityPolicy.RewardText(activeTier);
        if (next is null)
        {
            return new LadderProgress(
                true,
                activeTier is not null,
                DiscountProgressMetrics.CartonShare,
                countedMilli,
                VolumeQuantityPolicy.PersianUnit(discount),
                null,
                string.Empty,
                0,
                activeTier is null ? 0 : 100,
                activeLabel);
        }

        decimal nextMinimum = next.EffectiveMinimum;
        long nextMilli = (long)decimal.Round(
            nextMinimum * 1000m,
            0,
            MidpointRounding.AwayFromZero);
        string targetReward = VolumeQuantityPolicy.RewardText(next);
        return new LadderProgress(
            true,
            activeTier is not null,
            DiscountProgressMetrics.CartonShare,
            countedMilli,
            VolumeQuantityPolicy.PersianUnit(discount),
            nextMilli,
            $"از {next.MinQuantity} {VolumeQuantityPolicy.PersianUnit(discount)}",
            PositiveFractionMath.Compare(shareNumerator, shareDenominator, nextMinimum) < 0
                ? Math.Max(1, nextMilli - countedMilli)
                : 0,
            CartonProgressPercent(shareNumerator, shareDenominator, nextMinimum),
            activeLabel,
            targetReward);
    }

    private static int CartonProgressPercent(BigInteger numerator, BigInteger denominator, decimal target)
    {
        (BigInteger targetNumerator, BigInteger targetDenominator) = PositiveFractionMath.FromDecimal(target);
        BigInteger percent = numerator * targetDenominator * 100 / (denominator * targetNumerator);
        return (int)BigInteger.Min(99, percent);
    }
}
