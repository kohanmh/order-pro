using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Queries;
using OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;

internal sealed class GetStoreVendorBranchesQueryHandler(
    IStoreVendorQueryRepository repository,
    IPricingClient pricingClient)
    : IQueryHandler<GetStoreVendorBranchesQuery, IReadOnlyList<StoreVendorBranchResponse>>
{
    public async Task<Result<IReadOnlyList<StoreVendorBranchResponse>>> Handle(
        GetStoreVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {

        bool exists = await repository.StoreExistsAsync(request.StoreId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<StoreVendorBranchResponse>>(StoreErrors.NotFound(request.StoreId));
        }

        IReadOnlyList<StoreVendorBranchSqlRow> rows = await repository.GetStoreVendorBranchesAsync(request.StoreId, cancellationToken);

        IReadOnlyDictionary<Guid, VendorBranchLookup> names = await StoreVendorBranchNameComposer.LoadAsync(
            pricingClient,
            rows.Select(item => item.VendorBranchId),
            cancellationToken);

        StoreVendorBranchResponse[] items =
        [
            .. rows.Select(item =>
            {
                (string vendorName, string vendorBranchName, string vendorBranchCode) =
                    StoreVendorBranchNameComposer.Names(names, item.VendorBranchId);
                return new StoreVendorBranchResponse(
                    item.Id,
                    item.StoreId,
                    item.VendorId,
                    item.VendorBranchId,
                    vendorName,
                    vendorBranchName,
                    vendorBranchCode);
            })
        ];

        return items;
    }
}
