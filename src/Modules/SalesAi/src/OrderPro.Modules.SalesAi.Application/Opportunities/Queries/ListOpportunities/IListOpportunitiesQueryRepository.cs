namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities;

public interface IListOpportunitiesQueryRepository
{
    Task<IReadOnlyList<ListedOpportunity>> ReadAsync(ListOpportunitiesQuery request, CancellationToken cancellationToken);
}
