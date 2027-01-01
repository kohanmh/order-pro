namespace OrderPro.Modules.SalesAi.PublicApi.FieldSales;

public sealed record SalesAiOpportunityRequest(Guid CustomerId, Guid? ProductId, string Title, decimal Score, Guid StoreId,
    string? Reason = null, string? Source = null, string? OpportunityType = null, string? MetadataJson = null);