namespace OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

public sealed record ProductLookupDto(
    Guid Id,
    string Name,
    string Sku = "",
    int MinOrderQuantity = 1,
    int MaxOrderQuantity = 0,
    int PackSize = 1,
    decimal BasePrice = 0m,
    decimal TaxPercent = 0m,
    decimal DiscountPercent = 0m,
    decimal MaxMarginPercent = 0m,
    Guid? VendorId = null,
    bool IsActive = true);
