namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingVendorListPriceItem(Guid ProductId, int Quantity);

public sealed record PricingVendorListPrice(Guid ProductId, decimal Price, Guid VendorId);
