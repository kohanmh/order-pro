namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities;

public sealed record ListedOpportunity(
    Guid Id,
    Guid CustomerId,
    Guid? StoreId,
    Guid? ProductId,
    string Title,
    string OpportunityType,
    decimal Score,
    string Status,
    DateTime DetectedAtUtc);
