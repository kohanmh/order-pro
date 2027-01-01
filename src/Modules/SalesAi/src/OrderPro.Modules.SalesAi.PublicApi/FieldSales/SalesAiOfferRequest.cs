namespace OrderPro.Modules.SalesAi.PublicApi.FieldSales;

public sealed record SalesAiOfferRequest(Guid CustomerId, Guid ProductId, decimal Amount, Guid StoreId,
    int SuggestedQuantity = 1, string? Pitch = null, string? Reason = null);