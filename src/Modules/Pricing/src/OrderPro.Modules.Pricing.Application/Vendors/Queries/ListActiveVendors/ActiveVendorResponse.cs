namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.ListActiveVendors;

public sealed record ActiveVendorResponse(
    Guid Id,
    string Name,
    string? ImagePath);
