namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices;

public sealed record GetVendorListPricesQuery(
    IReadOnlyList<VendorListPriceItem> Items,
    Guid? VendorId,
    Guid? CustomerId,
    Guid? StoreId,
    Guid? VisitorVendorBranchId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null,
    IReadOnlySet<Guid>? AllowedVendorBranchIds = null,
    string AccessToken = "",
    IReadOnlyList<SelectedVendorListPriceOffer>? SelectedOffers = null) : IQuery<IReadOnlyList<VendorListPriceResponse>>;

public sealed record SelectedVendorListPriceOffer(
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid VendorProductId,
    int Quantity,
    int? MinimumQuantity);
