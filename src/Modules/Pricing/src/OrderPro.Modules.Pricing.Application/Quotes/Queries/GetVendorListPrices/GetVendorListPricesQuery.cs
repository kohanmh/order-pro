namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices;

public sealed record GetVendorListPricesQuery(
    IReadOnlyList<VendorListPriceItem> Items,
    Guid? VendorId,
    Guid? CustomerId,
    Guid? StoreId,
    bool IsVisitorSession = false,
    IReadOnlySet<Guid>? AllowedVendorBranchIds = null,
    Guid UserId = default,
    IReadOnlyList<SelectedVendorListPriceOffer>? SelectedOffers = null) : IQuery<IReadOnlyList<VendorListPriceResponse>>;

public sealed record SelectedVendorListPriceOffer(
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid VendorProductId,
    int Quantity,
    int? MinimumQuantity);
