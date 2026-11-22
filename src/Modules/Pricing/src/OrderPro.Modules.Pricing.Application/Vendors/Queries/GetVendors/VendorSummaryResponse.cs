namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendors;

public sealed record VendorSummaryResponse(Guid Id, string Name, string? ImagePath);
