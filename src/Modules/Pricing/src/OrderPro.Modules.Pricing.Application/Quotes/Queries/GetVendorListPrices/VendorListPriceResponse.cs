namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices;

public sealed record VendorListPriceResponse(
    Guid ProductId,
    decimal Price,
    Guid VendorId,
    Guid VendorBranchId,
    Guid VendorProductId,
    Guid PriceId,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc);

public sealed record VendorListPriceItem(
    Guid ProductId,
    int Quantity);
