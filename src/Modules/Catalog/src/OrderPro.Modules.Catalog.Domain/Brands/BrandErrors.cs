using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.Brands;

public static class BrandErrors
{
    public static Error NotFound(Guid brandId) =>
        Error.NotFound("Brands.NotFound", $"The brand with the identifier {brandId} was not found");

    public static readonly Error SlugAlreadyExists =
        Error.Conflict("Brands.SlugAlreadyExists", "Brand slug already exists");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Brands.ConcurrencyConflict", "Brand changed since it was loaded");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Brands.InvalidRowVersion", "Invalid row version");

    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Brands.IdempotencyKeyRequired", "Idempotency key is required");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Brands.IdempotencyConflict", "Idempotency key belongs to another payload");

    public static readonly Error InvalidCursor =
        Error.Problem("Brands.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error InvalidImagePath =
        Error.Problem("Brands.InvalidImagePath", "The image path is invalid");

    public static readonly Error ImageNotFound =
        Error.NotFound("Brands.ImageNotFound", "The uploaded image was not found");

    public static readonly Error EmptySelection =
        Error.Problem("Brands.EmptySelection", "Select at least one brand");

    public static readonly Error SlugRequired =
        Error.Problem("Brands.SlugRequired", "Brand slug is required");
}
