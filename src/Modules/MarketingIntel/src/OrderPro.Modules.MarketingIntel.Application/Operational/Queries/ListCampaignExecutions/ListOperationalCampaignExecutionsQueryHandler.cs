using OrderPro.Modules.MarketingIntel.Application.CampaignExecutions.Queries;
using OrderPro.Modules.MarketingIntel.Application.CampaignExecutions.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignExecutions;

internal sealed class ListOperationalCampaignExecutionsQueryHandler(ICampaignExecutionsQueryRepository queries)
    : IQueryHandler<ListOperationalCampaignExecutionsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalCampaignExecutionsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        IReadOnlyList<ListOperationalCampaignExecutionsRow> rows = await queries.ListOperationalCampaignExecutionsAsync(search, cancellationToken);

        return rows
            .Select(item => new OperationalRecord(
                item.Id,
                "campaign-executions",
                string.IsNullOrWhiteSpace(item.SkipReason) ? item.Status : $"{item.Status}:{item.SkipReason}",
                item.UpdatedAtUtc))
            .ToArray();
    }
}
