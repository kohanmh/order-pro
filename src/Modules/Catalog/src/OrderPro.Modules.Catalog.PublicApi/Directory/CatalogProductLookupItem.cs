namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record CatalogProductDisplayLookup(
    Guid Id,
    string Name,
    string Sku,
    string Unit,
    string DisplayUnit);

public sealed record CatalogProductLookupItem(
    Guid Id,
    string Name,
    string Sku,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    decimal BasePrice,
    decimal TaxPercent = 0m,
    decimal DiscountPercent = 0m,
    decimal MaxMarginPercent = 0m,
    Guid? VendorId = null,
    bool IsActive = true,
    int PiecesPerCarton = 1);
