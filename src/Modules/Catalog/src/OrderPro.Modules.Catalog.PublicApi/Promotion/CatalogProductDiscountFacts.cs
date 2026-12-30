namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record CatalogProductDiscountFacts(
    Guid ProductId,
    string ProductName,
    string ProductSku,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal TaxPercent,
    IReadOnlyList<Guid> CategoryIds,
    IReadOnlyList<Guid>? AllowedPaymentMethodIds,
    IReadOnlyList<Guid>? AllowedDeliveryMethodIds,
    Guid VendorId = default);
