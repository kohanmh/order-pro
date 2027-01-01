using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.GetCampaign;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.ListCampaigns;

internal sealed class ListCampaignsQueryHandler(ICampaignsQueryRepository queries)
    : IQueryHandler<ListCampaignsQuery, PaginatedResult<ListedCampaign>>
{
    public async Task<Result<PaginatedResult<ListedCampaign>>> Handle(
        ListCampaignsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        (int totalCount, IReadOnlyList<ListCampaignsRow> rows) = await queries.ListCampaignsAsync(search, page, pageSize, cancellationToken);

        List<ListedCampaign> items = [.. rows.Select(Map)];
        return new PaginatedResult<ListedCampaign>(items, page, pageSize, totalCount);
    }

    private static ListedCampaign Map(ListCampaignsRow row) =>
        new(
            row.Id,
            row.Title,
            row.Channel,
            row.Status,
            NamedOrNull(row.SegmentId, row.SegmentName),
            row.UpdatedAtUtc,
            row.BudgetLimit,
            row.BudgetSpent,
            row.CostPerMessage,
            row.MinChurnScore,
            row.MinPropensityScore,
            row.RequireInStockProductId,
            row.Hypothesis,
            row.ScheduledAtUtc,
            row.KpiName,
            row.ConversionWindowDays,
            row.ScenarioType);

    private static CampaignNamedRef? NamedOrNull(Guid? id, string? name) =>
        id is Guid value && value != Guid.Empty
            ? new CampaignNamedRef(value, name ?? string.Empty)
            : null;
}
