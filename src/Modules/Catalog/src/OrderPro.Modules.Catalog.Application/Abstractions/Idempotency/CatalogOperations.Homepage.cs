using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Homepage.Commands.Activation;
using OrderPro.Modules.Catalog.Application.Homepage.Commands.CreateHomepageSection;
using OrderPro.Modules.Catalog.Application.Homepage.Commands.DeleteHomepageSection;
using OrderPro.Modules.Catalog.Application.Homepage.Commands.UpdateHomepageSection;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal static partial class CatalogOperations
{
    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> UpdateHomepageSection(
        UpdateHomepageSectionCommand request, ICatalogMutationActor actor, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<Guid> productIds, IReadOnlyList<Guid> customerIds) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("UpdateHomepageSectionCommandHandler",
            request.Id,
            request.Title,
            request.DisplayType,
            request.MaxProducts,
            request.CategoryId,
            request.SortOrder,
            request.IsActive,
            request.StartsAtUtc,
            request.EndsAtUtc,
            productIds,
            customerIds,
            customerCategoryIds,
            storeCategoryIds,
            request.RowVersion));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> HomepageSectionActivation(
        HomepageSectionActivationCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("HomepageSectionActivationCommandHandler",
            "homepage-section-activation",
            request.Id,
            request.IsActive));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> DeleteHomepageSection(
        DeleteHomepageSectionCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("DeleteHomepageSectionCommandHandler", "homepage-sections-delete", request.Id));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> CreateHomepageSection(
        CreateHomepageSectionCommand request, ICatalogMutationActor actor, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<Guid> productIds, IReadOnlyList<Guid> customerIds) =>
        Resource(request.IdempotencyKey, actor, Fingerprint("CreateHomepageSectionCommandHandler",
            request.Title,
            request.DisplayType,
            request.MaxProducts,
            request.CategoryId,
            request.SortOrder,
            request.IsActive,
            request.StartsAtUtc,
            request.EndsAtUtc,
            productIds,
            customerIds,
            customerCategoryIds,
            storeCategoryIds));

}
