using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreCategory;

internal sealed class RemoveStoreCategoryCommandHandler(
    IStoreCommandRepository storeRepository,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<RemoveStoreCategoryCommand>
{
    public Task<Result> Handle(RemoveStoreCategoryCommand request, CancellationToken cancellationToken) =>
        transactions.ExecuteAsync(unitOfWork, ct => StageAsync(request, ct),
            TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);

    private async Task<Result> StageAsync(RemoveStoreCategoryCommand request, CancellationToken cancellationToken)
    {
        if (!await storeRepository.ExistsAsync(entity => entity.Id == request.StoreId, cancellationToken))
        {
            return Result.Failure(StoreErrors.NotFound(request.StoreId));
        }

        StoreCategoryMembership? membership = await storeRepository.GetCategoryMembershipAsync(
            request.StoreId,
            request.CategoryId,
            cancellationToken);

        if (membership is null)
        {
            return Result.Failure(StoreErrors.CategoryNotAssigned);
        }

        storeRepository.RemoveCategoryMembership(membership);

        return Result.Success();
    }
}
