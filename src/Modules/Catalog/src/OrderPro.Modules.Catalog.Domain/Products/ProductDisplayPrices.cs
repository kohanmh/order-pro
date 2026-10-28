namespace OrderPro.Modules.Catalog.Domain.Products;

public sealed record ProductDisplayPrices(
    decimal Price,
    decimal BasePrice,
    decimal DiscountPrice,
    decimal FinalPrice);
