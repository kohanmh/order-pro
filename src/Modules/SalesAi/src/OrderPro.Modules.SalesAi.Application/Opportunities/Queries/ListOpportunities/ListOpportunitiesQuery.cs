using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities;

public sealed record ListOpportunitiesQuery(
    Guid? CustomerId = null,
    Guid? StoreId = null) : IQuery<IReadOnlyList<ListedOpportunity>>;
