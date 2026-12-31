using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Commands.Activation;
using OrderPro.Modules.Catalog.Application.Products.Commands.ArchiveProduct;
using OrderPro.Modules.Catalog.Application.Products.Commands.BulkArchiveProducts;
using OrderPro.Modules.Catalog.Application.Products.Commands.CreateProduct;
using OrderPro.Modules.Catalog.Application.Products.Commands.ImportAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Commands.UpdateProduct;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal static partial class CatalogOperations
{
    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> ArchiveProduct(
        ArchiveProductCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("ArchiveProductCommandHandler", "products", request.Id));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> ProductActivation(
        ProductActivationCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("ProductActivationCommandHandler",
            "product-activation",
            request.Id,
            request.IsActive));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> CreateProduct(
        CreateProductCommand request, ICatalogMutationActor actor, IReadOnlyList<Guid> categoryIds, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<CreateProductImageItem> images) =>
        Resource(request.IdempotencyKey, actor, Fingerprint("CreateProductCommandHandler",
            request.Name,
            request.Slug,
            request.Sku,
            request.Unit,
            request.Barcode,
            request.BrandId,
            request.TaxRateId,
            request.Description,
            request.MinOrderQuantity,
            request.MaxOrderQuantity,
            request.PackSize,
            request.PiecesPerCarton,
            request.Price,
            request.IsFeatured,
            request.SortOrder,
            request.OutsourceId,
            request.VendorId,
            categoryIds,
            customerCategoryIds,
            storeCategoryIds,
            images));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> BulkArchiveProducts(
        BulkArchiveProductsCommand request, ICatalogMutationActor actor, IReadOnlyList<BulkArchiveProductItem> items) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("BulkArchiveProductsCommandHandler",
            "product-bulk-archive",
            string.Join(',', items.Select(item => item.Id).OrderBy(id => id))));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> ImportAdminProducts(
        ImportAdminProductsCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("ImportAdminProductsCommandHandler", "product-import", request.Csv));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> UpdateProduct(
        UpdateProductCommand request, ICatalogMutationActor actor, IReadOnlyList<Guid> categoryIds, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<UpdateProductImageItem>? images) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("UpdateProductCommandHandler",
            request.Id,
            request.Name,
            request.Slug,
            request.Unit,
            request.Barcode,
            request.BrandId,
            request.TaxRateId,
            request.Description,
            request.MinOrderQuantity,
            request.MaxOrderQuantity,
            request.PackSize,
            request.PiecesPerCarton,
            request.Price,
            request.IsFeatured,
            request.SortOrder,
            request.OutsourceId,
            categoryIds,
            customerCategoryIds,
            storeCategoryIds,
            request.RowVersion,
            images is null
                ? string.Empty
                : images));

}
