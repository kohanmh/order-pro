using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Commands.Create;

internal sealed class CreateVendorBranchAccessRequestCommandHandler(
    IVendorBranchAccessRequestRepository repository,
    IStoreRepository storeRepository,
    IPricingApi pricingApi,
    ICustomerRepository customerRepository,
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

        if (!await customerRepository.ExistsAsync(command.CustomerId, cancellationToken))
        {
            return Result.Failure<Guid>(StoreErrors.CustomerNotFound);
        }
        if (!await storeRepository.ExistsAsync(command.StoreId,cancellationToken))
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

        return request.IsFailure
            ? Result.Failure<Guid>(request.Error)
            : await repository.CreateIfEligibleAsync(request.Value, cancellationToken);
    }
}
