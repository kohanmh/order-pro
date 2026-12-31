using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Brands.Commands.ArchiveBrand;
using OrderPro.Modules.Catalog.Application.Brands.Commands.CreateBrand;
using OrderPro.Modules.Catalog.Application.Brands.Commands.UpdateBrand;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal static partial class CatalogOperations
{
    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> UpdateBrand(
        UpdateBrandCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("UpdateBrandCommandHandler",
            request.Id,
            request.Name,
            request.Slug,
            request.LatinName,
            request.ImagePath,
            request.Priority,
            request.IsActive,
            request.IsFavourite,
            request.RowVersion));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> CreateBrand(
        CreateBrandCommand request, ICatalogMutationActor actor) =>
        Resource(request.IdempotencyKey, actor, Fingerprint("CreateBrandCommandHandler",
            request.Name,
            request.Slug,
            request.LatinName,
            request.ImagePath,
            request.Priority,
            request.IsActive,
            request.IsFavourite));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> ArchiveBrand(
        ArchiveBrandCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("ArchiveBrandCommandHandler", "brands", request.Id));

}
