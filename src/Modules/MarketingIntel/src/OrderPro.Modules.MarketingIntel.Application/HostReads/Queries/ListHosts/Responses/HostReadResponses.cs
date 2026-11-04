namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

public sealed record HostCustomerResponse(
    Guid Id,
    string Code,
    string Name,
    string Phone,
    bool IsActive,
    DateTime CreatedAt);
