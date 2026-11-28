using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetPublicBannerMedia;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetPublicPushMedia;

internal sealed class GetPublicPushMediaQueryHandler
    : IQueryHandler<GetPublicPushMediaQuery, PublicMediaKeyResponse>
{
    public Task<Result<PublicMediaKeyResponse>> Handle(
        GetPublicPushMediaQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string name = (request.Name ?? string.Empty).Trim();
        if (name.Length == 0
            || name.Contains("..", StringComparison.Ordinal)
            || name.Contains('\\')
            || name.Contains('/'))
        {
            return Task.FromResult(Result.Failure<PublicMediaKeyResponse>(CampaignErrors.MediaFileRequired));
        }

        return Task.FromResult<Result<PublicMediaKeyResponse>>(
            new PublicMediaKeyResponse($"push_campaigns/{name}"));
    }
}
