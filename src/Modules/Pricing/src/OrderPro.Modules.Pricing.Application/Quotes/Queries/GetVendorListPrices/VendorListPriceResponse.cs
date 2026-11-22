namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices;

public sealed record VendorListPriceResponse(
    Guid ProductId,
    decimal Price,
    Guid VendorId);

public sealed record VendorListPriceItem(
    Guid ProductId,
    int Quantity);