using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RevokeStoreAccess;

internal sealed class RevokeStoreAccessCommandHandler(
    ICustomerAccessRepository accessRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<RevokeStoreAccessCommand>
{
    public async Task<Result> Handle(RevokeStoreAccessCommand request, CancellationToken cancellationToken)
    {
        bool removed = await accessRepository.RevokeStoreAccessAsync(request.Id, cancellationToken);
        if (!removed)
        {
            return Result.Failure(CustomerErrors.StoreAccessGrantNotFound(request.Id));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
