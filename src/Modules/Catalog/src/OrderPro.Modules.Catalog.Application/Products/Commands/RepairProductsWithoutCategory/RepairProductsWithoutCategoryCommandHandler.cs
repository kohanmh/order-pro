using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Products.Maintenance;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsWithoutCategory;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.RepairProductsWithoutCategory;

internal sealed class RepairProductsWithoutCategoryCommandHandler(
    IProductCommandRepository productRepository,
    ICategoryCommandRepository categoryRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<RepairProductsWithoutCategoryCommand, ProductCategoryAuditResponse>
{
    public async Task<Result<ProductCategoryAuditResponse>> Handle(
        RepairProductsWithoutCategoryCommand request,
        CancellationToken cancellationToken)
    {
        string action = (request.Action ?? string.Empty).Trim().ToLowerInvariant();
        Guid? categoryId = request.CategoryId is { } id && id != Guid.Empty ? id : null;
        Result validated = ProductCategoryGuard.ValidateMaintenanceAction(action, categoryId);
        if (validated.IsFailure)
        {
            return Result.Failure<ProductCategoryAuditResponse>(validated.Error);
        }

        IReadOnlyList<Product> rows = await productRepository.GetActiveWithoutCategoryAsync(cancellationToken);
        Guid[] ids = [.. rows.Select(x => x.Id)];
        string token = CatalogMaintenanceSnapshot.Compute(ids);

        bool apply = action != "report";
        if (apply)
        {
            if (request.ExpectedCount != rows.Count || !CatalogMaintenanceSnapshot.FixedEquals(request.SnapshotToken, token))
            {
                return Result.Failure<ProductCategoryAuditResponse>(ProductErrors.MaintenanceSnapshotChanged);
            }

            if (action == "deactivate")
            {
                DateTime now = dateTimeProvider.UtcNow;
                foreach (Product product in rows)
                {
                    product.Archive(now);
                }
            }
            else
            {
                if (!await categoryRepository.IsActiveAsync(categoryId!.Value, cancellationToken))
                {
                    return Result.Failure<ProductCategoryAuditResponse>(ProductErrors.AssignCategoryNotFound);
                }

                foreach (Product product in rows)
                {
                    product.ReplaceCategoryMemberships([categoryId.Value]);
                }
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new ProductCategoryAuditResponse(
            rows.Count,
            ids.Take(100).ToArray(),
            token,
            apply);
    }
}
