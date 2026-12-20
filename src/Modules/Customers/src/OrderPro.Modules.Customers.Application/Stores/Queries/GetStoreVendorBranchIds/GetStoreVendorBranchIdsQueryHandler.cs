using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchIds;

internal sealed class GetStoreVendorBranchIdsQueryHandler(IStoreVendorQueryRepository repository)
    : IQueryHandler<GetStoreVendorBranchIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetStoreVendorBranchIdsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty)
        {
            return Array.Empty<Guid>();
        }

        IReadOnlyList<Guid> branchIds = await repository.GetStoreVendorBranchIdsAsync(request.StoreId, cancellationToken);

        return Result.Success(branchIds);
    }
}
