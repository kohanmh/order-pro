using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunities;

public sealed record SalesOpportunityItemResponse(
    Guid Id,
    SalesOpportunityNamedRef Customer,
    SalesOpportunityNamedRef? Store,
    SalesOpportunityNamedRef? Product,
    string Title,
    string OpportunityType,
    decimal Score,
    string Status,
    DateTime DetectedAtUtc);
