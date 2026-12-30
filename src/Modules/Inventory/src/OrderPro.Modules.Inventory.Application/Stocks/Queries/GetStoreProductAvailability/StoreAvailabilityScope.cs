using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

internal static class StoreAvailabilityScope
{
    public static async Task<Result<IReadOnlyList<Guid>>> ResolveVendorBranchIdsAsync(
        ICustomerDirectoryApi customerApi,
        Guid storeId,
        Guid? explicitBranch,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> assignedBranches = await customerApi.GetStoreVendorBranchIdsAsync(
            storeId,
            cancellationToken);
        Guid[] branches = [.. assignedBranches.Where(id => id != Guid.Empty).Distinct()];
        if (explicitBranch is not Guid branch || branch == Guid.Empty)
        {
            return branches;
        }

        IReadOnlyList<Guid> selected = branches.Contains(branch) ? [branch] : [];
        return Result.Success(selected);
    }

    public static async Task<IReadOnlyList<Guid>> LoadWarehouseIdsAsync(
        IStocksQueryRepository repository,
        IReadOnlyList<Guid> vendorBranchIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. vendorBranchIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return [];
        }


        return await repository.LoadWarehouseIdsAsync(ids, cancellationToken);
    }
}
