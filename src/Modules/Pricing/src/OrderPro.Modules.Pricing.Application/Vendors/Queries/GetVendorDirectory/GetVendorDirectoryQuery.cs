namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;

public sealed record GetVendorDirectoryQuery : IQuery<IReadOnlyList<VendorDirectoryResponse>>;
