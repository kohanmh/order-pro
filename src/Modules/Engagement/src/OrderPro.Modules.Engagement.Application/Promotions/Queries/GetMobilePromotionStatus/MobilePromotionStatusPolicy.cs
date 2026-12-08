using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

internal static class MobilePromotionStatusPolicy
{
    public static string ResolveStatusCode(
        DiscountCandidate candidate,
        IReadOnlyList<(Guid? ProductId, LadderProgress? Progress)> progressItems,
        bool applied,
        Guid? paymentMethodId,
        IReadOnlyCollection<string> couponCodes,
        bool? comboPurchaseMet = null)
    {
        Discount scheme = candidate.Scheme;
        if (applied)
        {
            return MobilePromotionStatusCodes.Applied;
        }

        bool measurable = progressItems.Count == 0
            || progressItems.Any(item =>
                item.Progress is { ShowProgress: true }
                || item.Progress is { ShowProgress: false, IsActive: true });

        bool anyUnmeasurableVolume = VolumeQuantityPolicy.IsCarton(scheme)
            && progressItems.Any(item =>
                item.Progress is { ShowProgress: false, IsActive: false, Metric: DiscountProgressMetrics.Quantity });

        if (!measurable && anyUnmeasurableVolume)
        {
            return MobilePromotionStatusCodes.NotMeasurable;
        }

        bool purchaseMet = comboPurchaseMet ?? IsPurchaseConditionMet(scheme, progressItems);
        if (!purchaseMet)
        {
            return anyUnmeasurableVolume && progressItems.All(item =>
                item.Progress is null || item.Progress is { ShowProgress: false, IsActive: false })
                ? MobilePromotionStatusCodes.NotMeasurable
                : MobilePromotionStatusCodes.ProgressIncomplete;
        }

        if (scheme.PaymentMethodId is Guid required
            && required != Guid.Empty
            && paymentMethodId != required)
        {
            return MobilePromotionStatusCodes.QuantityMetPaymentPending;
        }

        if (scheme.RequiresCode)
        {
            var codes = couponCodes
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code => code.Trim().ToUpperInvariant())
                .ToHashSet(StringComparer.Ordinal);
            if (!codes.Contains(scheme.Code.Trim().ToUpperInvariant()))
            {
                return MobilePromotionStatusCodes.QuantityMetCodePending;
            }
        }

        // Purchase side is met but quote did not apply this scheme (exclusive/priority/capacity).
        return MobilePromotionStatusCodes.ConditionsMetNotApplied;
    }

    public static bool IsPurchaseConditionMet(
        Discount scheme,
        IReadOnlyList<(Guid? ProductId, LadderProgress? Progress)> progressItems)
    {
        if (progressItems.Count == 0)
        {
            return scheme.Category is not DiscountCategory.Volume and not DiscountCategory.Cart and not DiscountCategory.Combo;
        }

        // Multi-product volume: each product progresses independently — overall purchase met
        // when at least one measurable product ladder is active (engine applies per product).
        if (scheme.Category == DiscountCategory.Volume && progressItems.Any(item => item.ProductId.HasValue))
        {
            (Guid? ProductId, LadderProgress? Progress)[] measurable =
            [
                .. progressItems.Where(item =>
                    item.Progress is { ShowProgress: true } || item.Progress is { IsActive: true })
            ];
            if (measurable.Length == 0)
            {
                return false;
            }

            return measurable.Any(item => item.Progress?.IsActive == true);
        }

        if (scheme.Category == DiscountCategory.Volume)
        {
            return progressItems.Any(item => item.Progress is { IsActive: true } progress
                && progress.Metric is DiscountProgressMetrics.Quantity or DiscountProgressMetrics.CartonShare
                    or DiscountProgressMetrics.None);
        }

        return progressItems.All(item =>
            item.Progress is null
            || item.Progress is { ShowProgress: false, IsActive: true }
            || item.Progress is { IsActive: true });
    }

    public static string? OrderableRemainingNote(
        Discount scheme,
        IReadOnlyList<DiscountTier> tiers,
        LadderProgress? progress,
        int piecesPerCarton,
        int packStep)
    {
        if (progress is null || progress.IsActive || progress.RemainingQuantity <= 0)
        {
            return null;
        }

        int step = Math.Max(0, packStep);
        if (step <= 0)
        {
            return null;
        }

        long remaining = progress.RemainingQuantity;
        if (remaining % step == 0)
        {
            return null;
        }

        long rounded = (remaining + step - 1) / step * step;
        if (VolumeQuantityPolicy.IsCarton(scheme) && piecesPerCarton > 0 && progress.TargetQuantity is long target)
        {
            int? firstPieces = tiers.Count == 0
                ? null
                : VolumeQuantityPolicy.FirstPiecesForTierMinimum(
                    scheme,
                    tiers.OrderBy(tier => tier.EffectiveMinimum).First(),
                    piecesPerCarton);
            if (firstPieces is int pieces && pieces > progress.CountedQuantity)
            {
                rounded = pieces - progress.CountedQuantity;
                if (rounded <= 0)
                {
                    return null;
                }
            }
            else if (target > progress.CountedQuantity)
            {
                // Keep orderable ceil by pack step toward the piece target.
            }
        }

        if (rounded == remaining)
        {
            return null;
        }

        return $"orderable:{rounded}";
    }
}
