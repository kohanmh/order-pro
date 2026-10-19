using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;

public sealed record GetSalesOpportunityQuery(Guid Id) : IQuery<SalesOpportunityResponse>;
