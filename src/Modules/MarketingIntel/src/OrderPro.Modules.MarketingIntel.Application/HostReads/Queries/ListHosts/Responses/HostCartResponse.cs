namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

public sealed record HostCartResponse(
    Guid Id,
    Guid UserId,
    Guid CustomerId,
    Guid? StoreId,
    int ItemCount,
    DateTime UpdatedAtUtc);
