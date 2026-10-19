namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;

public sealed record SalesOpportunityResponse(
    Guid Id,
    SalesOpportunityNamedRef Customer,
    SalesOpportunityNamedRef? Store,
    SalesOpportunityNamedRef? User,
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
