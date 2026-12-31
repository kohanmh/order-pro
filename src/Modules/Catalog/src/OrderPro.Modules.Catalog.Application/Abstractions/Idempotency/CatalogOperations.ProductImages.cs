using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.ProductImages.Commands.ArchiveProductImage;
using OrderPro.Modules.Catalog.Application.ProductImages.Commands.CreateGlobalProductImage;
using OrderPro.Modules.Catalog.Application.ProductImages.Commands.CreateProductImage;
using OrderPro.Modules.Catalog.Application.ProductImages.Commands.UpdateGlobalProductImage;
using OrderPro.Modules.Catalog.Application.ProductImages.Commands.UpdateProductImage;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal static partial class CatalogOperations
{
    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> ArchiveProductImage(
        ArchiveProductImageCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("ArchiveProductImageCommandHandler", "product-images", request.Id));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> CreateGlobalProductImage(
        CreateGlobalProductImageCommand request, ICatalogMutationActor actor) =>
        Resource(request.IdempotencyKey, actor, Fingerprint("CreateGlobalProductImageCommandHandler",
            request.ProductId,
            request.ImagePath,
            request.AltText,
            request.IsPrimary,
            request.SortOrder));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> UpdateGlobalProductImage(
        UpdateGlobalProductImageCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("UpdateGlobalProductImageCommandHandler",
            request.Id,
            request.ProductId,
            request.ImagePath,
            request.AltText,
            request.IsPrimary,
            request.SortOrder,
            request.RowVersion));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> CreateProductImage(
        CreateProductImageCommand request, ICatalogMutationActor actor) =>
        Resource(request.IdempotencyKey, actor, Fingerprint("CreateProductImageCommandHandler",
            request.ProductId,
            request.ImagePath,
            request.AltText,
            request.IsPrimary,
            request.SortOrder));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> UpdateProductImage(
        UpdateProductImageCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("UpdateProductImageCommandHandler",
            request.ProductId,
            request.Id,
            request.ImagePath,
            request.AltText,
            request.IsPrimary,
            request.SortOrder,
            request.RowVersion));

}
