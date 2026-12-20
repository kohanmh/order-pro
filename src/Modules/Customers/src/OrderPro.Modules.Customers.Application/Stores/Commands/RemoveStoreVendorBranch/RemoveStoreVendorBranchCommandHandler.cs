using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreVendorBranch;

internal sealed class RemoveStoreVendorBranchCommandHandler(
    IStoreCommandRepository storeRepository,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<RemoveStoreVendorBranchCommand>
{
    public async Task<Result> Handle(RemoveStoreVendorBranchCommand request, CancellationToken cancellationToken)
    {
        if (!await storeRepository.ExistsAsync(entity => entity.Id == request.StoreId, cancellationToken))
        {
            return Result.Failure(StoreErrors.NotFound(request.StoreId));
        }

        StoreVendorBranch? mapping = await storeRepository.GetVendorBranchAsync(
            request.StoreId,
            request.Id,
            cancellationToken);

        if (mapping is null)
        {
            return Result.Failure(StoreErrors.VendorBranchMappingNotFound);
        }

        storeRepository.RemoveVendorBranch(mapping);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
