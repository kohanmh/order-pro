namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

public sealed record HostOrderResponse(
    Guid Id,
    string OrderNumber,
    Guid CustomerId,
    Guid? StoreId,
    string Status,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    string Currency,
    DateTime CreatedAtUtc);
