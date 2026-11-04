namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

public sealed record HostProductResponse(
    Guid Id,
    string Name,
    string Slug,
    string Sku,
    decimal BasePrice,
    bool IsActive,
    DateTime CreatedAtUtc);
