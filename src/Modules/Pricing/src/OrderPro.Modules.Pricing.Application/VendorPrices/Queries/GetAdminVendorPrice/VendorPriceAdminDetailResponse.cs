namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrice;

public sealed record NamedRef(Guid Id, string Name);

public sealed record VendorPriceAdminDetailResponse(
    Guid Id,
    int MinimumQuantity,
    decimal Price,
    decimal UnitCost,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    DateTime? ValidToUtc,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion,
    string ScopeKind,
    NamedRef? Customer,
    NamedRef? Store,
    NamedRef? Vendor,
    NamedRef? VendorBranch,
    NamedRef VendorProduct);
