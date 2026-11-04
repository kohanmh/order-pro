namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

public sealed record HostStoreResponse(
    Guid Id,
    Guid CustomerId,
    string Name,
    string Code,
    string Phone,
    bool IsActive);
