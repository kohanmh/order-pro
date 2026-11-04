namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

public sealed record HostOrderEconomicsResponse(
    Guid OrderId,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    long NetRevenueMinorUnits,
    string Currency,
    bool MarginAvailable,
    string Note);
