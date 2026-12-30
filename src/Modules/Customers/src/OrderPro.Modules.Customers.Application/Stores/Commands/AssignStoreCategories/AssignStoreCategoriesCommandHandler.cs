using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.AssignStoreCategories;

internal sealed class AssignStoreCategoriesCommandHandler(
    IStoreCommandRepository storeRepository,
    IStoreCategoryCommandRepository storeCategoryRepository,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<AssignStoreCategoriesCommand>
{
    public Task<Result> Handle(AssignStoreCategoriesCommand request, CancellationToken cancellationToken) =>
        transactions.ExecuteAsync(unitOfWork, ct => StageAsync(request, ct),
            TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);

    private async Task<Result> StageAsync(AssignStoreCategoriesCommand request, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = IdentifierNormalizer.Normalize(request.CategoryIds);
        if (categoryIds.Length == 0)
        {
            return Result.Failure(StoreErrors.InvalidCategories);
        }

        if (!await storeRepository.ExistsAsync(entity => entity.Id == request.StoreId, cancellationToken))
        {
            return Result.Failure(StoreErrors.NotFound(request.StoreId));
        }

        if (!await storeCategoryRepository.ExistAllAsync(categoryIds, cancellationToken))
        {
            return Result.Failure(StoreErrors.InvalidCategories);
        }

        var assigned = (await storeRepository.GetAssignedCategoryIdsAsync(request.StoreId, cancellationToken))
            .ToHashSet();

        foreach (Guid categoryId in categoryIds)
        {
            if (assigned.Add(categoryId))
            {
                storeRepository.AddCategoryMembership(
                    StoreCategoryMembership.Create(request.StoreId, categoryId));
            }
        }

        return Result.Success();
    }
}
