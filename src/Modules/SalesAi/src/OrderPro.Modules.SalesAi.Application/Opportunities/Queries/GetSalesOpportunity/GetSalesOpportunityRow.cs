namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;

public sealed record GetSalesOpportunityRow(
        Guid Id,
        Guid CustomerId,
        Guid? StoreId,
        Guid? UserId,
        Guid? ProductId,
        string OpportunityType,
        string Title,
        string Reason,
        decimal Score,
        string Status,
        string MetadataJson,
        DateTime DetectedAtUtc,
        DateTime? ExpiresAtUtc,
        string Source,
        DateTime CreatedAtUtc);
