using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities;

internal sealed class ListOpportunitiesQueryHandler(ISalesAiRepository store)
    : IQueryHandler<ListOpportunitiesQuery, IReadOnlyList<ListedOpportunity>>
{
    public async Task<Result<IReadOnlyList<ListedOpportunity>>> Handle(ListOpportunitiesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<SalesOpportunity> rows = await store.ListOpportunitiesAsync(cancellationToken);
        return rows
            .Where(item => request.CustomerId is null || item.CustomerId == request.CustomerId)
            .Where(item => request.StoreId is null || item.StoreId == request.StoreId)
            .Select(item => new ListedOpportunity(
                item.Id,
                item.CustomerId,
                item.StoreId,
                item.ProductId,
                item.Title,
                item.OpportunityType.ToString(),
                item.Score,
                item.Status.ToString(),
                item.DetectedAtUtc))
            .ToArray();
    }
}
