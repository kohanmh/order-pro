using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.Shared;

internal static class VolumeTierProgressMapper
{
    public static VolumeTierProgressResponse ToResponse(VolumeTierProgressView tier)
    {
        VolumeTierEligibility? evaluation = tier.Evaluation;
        return new VolumeTierProgressResponse(
            tier.TierId,
            tier.TierOrder,
            tier.CalculationBasis,
            tier.MinValue,
            tier.MaxValue,
            tier.CurrentValue,
            tier.RemainingValue,
            tier.ProgressPercent,
            tier.IsEligible,
            tier.IsSelected,
            tier.ExceededMaximum,
            tier.RewardText,
            tier.Status,
            tier.EligibleProductIds,
            tier.DistinctProductCount,
            tier.MinDistinctProducts,
            tier.MaxDistinctProducts,
            tier.MissingDistinctProducts,
            tier.ExcessDistinctProducts,
            tier.DistinctSatisfied,
            tier.PurchaseSatisfied,
            tier.DistinctProgressPercent,
            tier.PurchaseProgressPercent,
            evaluation?.DiscountId ?? Guid.Empty,
            evaluation?.IsApplied ?? false,
            evaluation?.RequiredProductsSatisfied ?? true,
            evaluation is null ? null : ToConditions(evaluation),
            evaluation is null ? null : [.. evaluation.ProductEvaluations.Select(ToProduct)],
            evaluation?.ReasonCodes,
            evaluation is null
                ? null
                : new VolumeTierRewardResponse(
                    evaluation.RewardKind.ToString(),
                    evaluation.RewardValue,
                    evaluation.RewardScope.ToString(),
                    0),
            evaluation?.PresentProductIds,
            evaluation?.QualifiedProductIds,
            evaluation?.QualifiedLineIds,
            evaluation?.RewardLineIds);
    }

    private static VolumeTierConditionsResponse ToConditions(VolumeTierEligibility evaluation) =>
        new(
            ToCondition(evaluation.QuantityCondition),
            ToCondition(evaluation.CartonCondition),
            ToCondition(evaluation.AmountCondition),
            ToCondition(evaluation.DistinctProductCondition));

    private static TierConditionResponse ToCondition(TierRangeCondition condition) =>
        new(
            condition.Minimum,
            condition.Maximum,
            condition.Current,
            condition.Remaining,
            condition.Excess,
            condition.Status.ToString());

    private static TierProductConditionResponse ToProduct(TierProductEvaluation product) =>
        new(
            product.ProductId,
            product.IsRequired,
            product.MinQuantity,
            product.MaxQuantity,
            product.ActualQuantity,
            product.QuantityToAdd,
            product.QuantityToReduce,
            product.Status.ToString());
}
