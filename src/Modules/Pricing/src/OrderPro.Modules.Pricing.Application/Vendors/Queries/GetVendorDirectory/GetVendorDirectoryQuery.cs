namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;

public sealed record GetVendorDirectoryQuery : IQuery<IReadOnlyList<VendorDirectoryItem>>;

public sealed record VendorDirectoryItem(Guid Id, string Code, string Name, bool IsActive);
