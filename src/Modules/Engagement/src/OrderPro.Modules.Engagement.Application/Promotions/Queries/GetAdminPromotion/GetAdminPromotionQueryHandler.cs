using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotions;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotion;

internal sealed class GetAdminPromotionQueryHandler(IPromotionAdminQueryRepository queries)
    : IQueryHandler<GetAdminPromotionQuery, PromotionAdminResponse>
{
    public async Task<Result<PromotionAdminResponse>> Handle(
        GetAdminPromotionQuery request,
        CancellationToken cancellationToken)
    {
        PromotionAdminRow? row = await queries.GetDetailAsync(request.Id, cancellationToken);
        return row is null
            ? Result.Failure<PromotionAdminResponse>(PromotionErrors.NotFound(request.Id))
            : PromotionAdminMapping.ToResponse(row);
    }
}
