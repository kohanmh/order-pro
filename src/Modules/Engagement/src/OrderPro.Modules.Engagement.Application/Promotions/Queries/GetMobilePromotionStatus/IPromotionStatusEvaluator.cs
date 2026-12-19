using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

internal interface IPromotionStatusEvaluator
{
    Task<IReadOnlyList<(Guid PromotionId, Result<MobilePromotionStatusResponse> Result)>> EvaluateManyAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<Guid> promotionIds,
        CustomerStorefrontAudience storefront,
        PromotionCartSnapshot? cart,
        CancellationToken cancellationToken);
}
