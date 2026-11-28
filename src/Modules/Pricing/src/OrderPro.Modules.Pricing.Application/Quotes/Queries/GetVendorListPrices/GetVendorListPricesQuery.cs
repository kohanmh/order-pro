namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices;

public sealed record GetVendorListPricesQuery(
    IReadOnlyList<VendorListPriceItem> Items,
    Guid? VendorId,
    Guid? CustomerId,
    Guid? StoreId,
    Guid? VisitorVendorBranchId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null,
    IReadOnlySet<Guid>? AllowedVendorBranchIds = null,
    string AccessToken = "") : IQuery<IReadOnlyList<VendorListPriceResponse>>;
