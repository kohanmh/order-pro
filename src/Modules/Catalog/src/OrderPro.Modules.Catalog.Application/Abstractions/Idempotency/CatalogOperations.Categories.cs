using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Categories.Commands.ArchiveCategory;
using OrderPro.Modules.Catalog.Application.Categories.Commands.CreateCategory;
using OrderPro.Modules.Catalog.Application.Categories.Commands.UpdateCategory;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal static partial class CatalogOperations
{
    public static Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> CreateCategory(
        CreateCategoryCommand request, ICatalogMutationActor actor, IReadOnlyList<Guid> paymentMethodIds, IReadOnlyList<Guid> deliveryMethodIds) =>
        Resource(request.IdempotencyKey, actor, Fingerprint("CreateCategoryCommandHandler",
            request.Name,
            request.Slug,
            request.ParentId,
            request.ImagePath,
            request.SortOrder,
            request.TaxRateId,
            request.IsActive,
            paymentMethodIds,
            deliveryMethodIds));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> UpdateCategory(
        UpdateCategoryCommand request, ICatalogMutationActor actor, IReadOnlyList<Guid> paymentMethodIds, IReadOnlyList<Guid> deliveryMethodIds) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("UpdateCategoryCommandHandler",
            request.Id,
            request.Name,
            request.Slug,
            request.ParentId,
            request.ImagePath,
            request.SortOrder,
            request.TaxRateId,
            request.IsActive,
            paymentMethodIds,
            deliveryMethodIds,
            request.RowVersion));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> ArchiveCategory(
        ArchiveCategoryCommand request, ICatalogMutationActor actor) =>
        Resource(request.IdempotencyKey, actor, Fingerprint("ArchiveCategoryCommandHandler", "categories", request.Id));

}
