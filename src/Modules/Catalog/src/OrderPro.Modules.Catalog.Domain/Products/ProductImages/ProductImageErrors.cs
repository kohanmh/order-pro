
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.Products.ProductImages;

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

    public static readonly Error FileRequired =
        Error.Problem("ProductImages.FileRequired", "An image file is required");

    public static readonly Error FileTooLarge =
        Error.Problem("ProductImages.FileTooLarge", "The image exceeds the allowed size");

    public static readonly Error FileTypeNotAllowed =
        Error.Problem("ProductImages.FileTypeNotAllowed", "The image type is not allowed");

    public static readonly Error InvalidImagePath =
        Error.Problem("Catalog.InvalidImagePath", "The image path is invalid");

    public static readonly Error ImageNotFound =
        Error.NotFound("Catalog.ImageNotFound", "The uploaded image was not found");

    public static readonly Error DuplicateImagePath =
        Error.Conflict("Catalog.DuplicateImagePath", "The product already has this image path");

    public static readonly Error InvalidUploadGroup =
        Error.Problem("Catalog.InvalidUploadGroup", "The upload group is not allowed");

    public static readonly Error TempFileRequired =
        Error.Problem("Catalog.TempFileRequired", "Only files in the temp folder can be deleted");

    public static readonly Error TempFileNotFound =
        Error.NotFound("Catalog.TempFileNotFound", "The temp file was not found");
}
