using Microsoft.Extensions.Logging;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

internal static class VolumeInvalidPackagingLog
{
    public static void Write(
        ILogger logger,
        IReadOnlyList<DiscountCandidate> candidates,
        IReadOnlyList<DiscountLine> lines)
    {
        foreach (DiscountCandidate candidate in candidates)
        {
            if (candidate.Scheme.Category != DiscountCategory.Volume)
            {
                continue;
            }

            foreach (DiscountTier tier in candidate.Tiers)
            {
                VolumeTierEligibility evaluation = VolumeTierEligibilityEvaluator.Evaluate(
                    candidate.Scheme.Id,
                    tier,
                    lines);
                if (evaluation.ReasonCode != "InvalidPackaging")
                {
                    continue;
                }

                logger.LogWarning(
                    "Volume tier skipped because carton packaging is invalid. DiscountId={DiscountId} TierId={TierId} TierOrder={TierOrder} Reason={Reason}",
                    candidate.Scheme.Id,
                    tier.Id,
                    tier.TierOrder,
                    evaluation.ReasonCode);
            }
        }
    }
}
