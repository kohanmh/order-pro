using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Commands.Create;

internal sealed class CreateVendorBranchAccessRequestCommandHandler(
    IVendorBranchAccessRequestCommandRepository repository,
    IStoreCommandRepository storeRepository,
    IPricingApi pricingApi,
    ICustomerCommandRepository customerRepository,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<CreateVendorBranchAccessRequestCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        CreateVendorBranchAccessRequestCommand command,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<VendorLookup> vendors = await pricingApi.GetVendorsAsync(cancellationToken);
        if(!vendors.Any(x=>x.Id == command.VendorId))
        {
            return Result.Failure<Guid>(StoreErrors.VendorNotFound);
        }

        if (!await customerRepository.ExistsUndeletedAsync(command.CustomerId, cancellationToken))
        {
            return Result.Failure<Guid>(StoreErrors.CustomerNotFound);
        }
        if (!await storeRepository.ExistsAsync(entity => entity.Id == command.StoreId, cancellationToken))
        {
            return Result.Failure<Guid>(StoreErrors.NotFound(command.StoreId));
        }

        bool existsStoreVendorBranch = await storeRepository.ExistsStoreVendorBranchAsync(command.StoreId, command.VendorId, cancellationToken);

        if (existsStoreVendorBranch)
        {
            return Result.Failure<Guid>(StoreErrors.VendorBranchAlreadyExists);
        }

        Result<VendorBranchAccessRequest> request = VendorBranchAccessRequest.Create(
            command.UserId,
            command.CustomerId,
            command.StoreId,
            command.VendorId,
            dateTimeProvider.UtcNow);

        if (request.IsFailure)
        {
            return Result.Failure<Guid>(request.Error);
        }

        Result saved = await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork,
                token => repository.StageIfEligibleAsync(request.Value, token), TransactionIsolation.Serializable, ct),
            VendorBranchAccessRequestErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
        return saved.IsSuccess ? Result.Success(request.Value.Id) : Result.Failure<Guid>(saved.Error);
    }
}
