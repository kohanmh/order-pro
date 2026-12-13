namespace OrderPro.Modules.Assistant.Application.Abstractions.Catalog;

public sealed record AssistantProductHit(
    Guid ProductId,
    string Name,
    string? Brand,
    decimal? Price,
    bool InStock,
    Guid? VendorProductId = null,
    string? Currency = null,
    string? SkipReason = null,
    bool? IsActive = null,
    string? Barcode = null,
    decimal? VendorPrice = null,
    decimal? DiscountPercent = null,
    decimal? TaxPercent = null);
