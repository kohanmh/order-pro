namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

public sealed record HostStockResponse(
    Guid Id,
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    DateTime? UpdatedAtUtc);
