using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreCategory;

internal sealed class RemoveStoreCategoryCommandHandler(
    IStoreRepository storeRepository,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<RemoveStoreCategoryCommand>
{
    public async Task<Result> Handle(RemoveStoreCategoryCommand request, CancellationToken cancellationToken)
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

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
