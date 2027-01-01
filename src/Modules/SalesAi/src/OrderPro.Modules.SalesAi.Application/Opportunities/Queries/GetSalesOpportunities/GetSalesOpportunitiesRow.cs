namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunities;

public sealed record GetSalesOpportunitiesRow(
        Guid Id,
        Guid CustomerId,
        Guid? StoreId,
        Guid? ProductId,
        string Title,
        string OpportunityType,
        decimal Score,
        string Status,
        DateTime DetectedAtUtc);
