namespace OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

public sealed record ProductLookupDto(
    Guid Id,
    string Name,
    string Sku = "",
    int MinOrderQuantity = 1,
    int MaxOrderQuantity = 0,
    int PackSize = 1,
    decimal BasePrice = 0m);
