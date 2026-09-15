using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.Products;

public static class ProductImageErrors
{
    public static Error NotFound(Guid imageId) =>
        Error.NotFound("ProductImages.NotFound", $"The product image with the identifier {imageId} was not found");

    public static readonly Error ProductRequired =
        Error.Problem("ProductImages.ProductRequired", "Product identifier is required");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("ProductImages.ConcurrencyConflict", "Product image changed since it was loaded");

    public static readonly Error InvalidRowVersion =
        Error.Problem("ProductImages.InvalidRowVersion", "Invalid row version");
}
