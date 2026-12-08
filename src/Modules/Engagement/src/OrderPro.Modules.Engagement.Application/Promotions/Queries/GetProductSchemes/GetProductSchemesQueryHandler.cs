using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetProductSchemes;

internal sealed class GetProductSchemesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetProductSchemesQuery, IReadOnlyList<PromotionDiscoveryResponse>>
{
    public async Task<Result<IReadOnlyList<PromotionDiscoveryResponse>>> Handle(
        GetProductSchemesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<PromotionDiscoveryResponse>>(DiscountErrors.InvalidPreview);
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: true, cancellationToken: cancellationToken);
        var audience = new DiscountAudience(
            request.CustomerId,
            (request.CustomerCategoryIds ?? []).ToHashSet(),
            (request.StoreCategoryIds ?? []).ToHashSet(),
            null,
            []);
        PromotionDiscoveryResponse[] items = DiscountDiscoveryPolicy
            .ProductSchemes(candidates, request.ProductId, (request.CategoryIds ?? []).ToHashSet(), now)
            .Where(x => DiscountEngine.AudienceMatches(x, audience))
            .Select(x =>
            {
                HashSet<Guid> focusCategories = [.. request.CategoryIds ?? []];
                IReadOnlyList<Guid> cartProductIds = request.CartProductIds ?? [];
                IReadOnlyList<int> cartProductQuantities = request.CartProductQuantities ?? [];
                IReadOnlyList<int> cartProductPiecesPerCarton = request.CartProductPiecesPerCarton ?? [];
                LadderProgress? progress =
                    DiscountProgressPolicy.ProductSchemesCartonProgress(
                        x,
                        request.ProductId,
                        focusCategories,
                        Math.Max(0, request.Quantity),
                        Math.Max(0, request.PiecesPerCarton),
                        cartProductIds,
                        cartProductQuantities,
                        cartProductPiecesPerCarton,
                        Math.Max(0, request.CartSubtotalMinorUnits))
                    ?? DiscountProgressPolicy.Calculate(
                        x,
                        DiscountProgressPolicy.ProductSchemesVolumeQuantity(
                            x,
                            request.ProductId,
                            focusCategories,
                            Math.Max(0, request.Quantity),
                            cartProductIds,
                            cartProductQuantities),
                        Math.Max(0, request.PiecesPerCarton),
                        Math.Max(0, request.CartSubtotalMinorUnits),
                        cartProductIds.ToHashSet());
                LadderProgressResponse? progressResponse = progress is null
                    ? null
                    : new LadderProgressResponse(
                        progress.ShowProgress,
                        progress.IsActive,
                        progress.Metric,
                        progress.CountedQuantity,
                        progress.UnitLabel,
                        progress.TargetQuantity,
                        progress.TargetLabel,
                        progress.RemainingQuantity,
                        progress.ProgressPercent,
                        progress.ActiveLabel,
                        progress.TargetReward);
                return PromotionDiscoveryMapper.ToResponse(
                    x,
                    now.AddDays(3),
                    progressResponse,
                    endingSoonOverride: false);
            })
            .ToArray();
        return items;
    }
}
