using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

internal sealed class GetAdminPushCampaignsQueryHandler(IPushCampaignQueryRepository queries)
    : IQueryHandler<GetAdminPushCampaignsQuery, PaginatedResult<PushCampaignAdminResponse>>
{
    public async Task<Result<PaginatedResult<PushCampaignAdminResponse>>> Handle(
        GetAdminPushCampaignsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, IReadOnlyList<PushCampaignAdminRow> rows) = await queries.GetPageAsync(term, page, pageSize, request.Status, request.CreatedFromUtc, request.CreatedToUtc, cancellationToken);
        var items = rows.Select(PushCampaignAdminMapping.ToResponse).ToList();
        return new PaginatedResult<PushCampaignAdminResponse>(items, page, pageSize, totalCount);
    }
}
