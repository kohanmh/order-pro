namespace OrderPro.Modules.MarketingIntel.PublicApi.Events;

public sealed record ServerCustomerEvent(string Name, Guid? CustomerId, Guid? UserId, string? PayloadJson, string? EventKey);
