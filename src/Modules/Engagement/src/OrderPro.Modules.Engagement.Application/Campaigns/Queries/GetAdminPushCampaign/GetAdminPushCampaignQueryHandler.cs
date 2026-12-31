using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaign;

internal sealed class GetAdminPushCampaignQueryHandler(IPushCampaignQueryRepository queries)
    : IQueryHandler<GetAdminPushCampaignQuery, PushCampaignAdminResponse>
{
    public async Task<Result<PushCampaignAdminResponse>> Handle(
        GetAdminPushCampaignQuery request,
        CancellationToken cancellationToken)
    {
        PushCampaignAdminRow? row = await queries.GetDetailAsync(request.Id, cancellationToken);
        return row is null
            ? Result.Failure<PushCampaignAdminResponse>(CampaignErrors.NotFound(request.Id))
            : PushCampaignAdminMapping.ToResponse(row);
    }
}
