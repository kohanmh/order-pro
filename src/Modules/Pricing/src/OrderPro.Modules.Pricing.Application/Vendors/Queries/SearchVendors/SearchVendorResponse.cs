namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors;

public sealed record SearchVendorsResponse(
    IReadOnlyList<SearchVendorResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchVendorResponse(
    Guid Id,
    string Name,
    string? ImagePath);
