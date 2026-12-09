using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

internal static class StoreAvailabilityScope
{
    public static async Task<Result<IReadOnlyList<Guid>>> ResolveVendorBranchIdsAsync(
        ICustomerApi customerApi,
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
        DbConnection connection,
        IReadOnlyList<Guid> vendorBranchIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. vendorBranchIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return [];
        }

        const string sql =
            """
            SELECT w.Id
            FROM [inventory].Warehouses AS w
            WHERE w.IsActive = 1
              AND w.VendorBranchId IN @VendorBranchIds
            ORDER BY w.Code, w.Id;
            """;

        return (await connection.QueryAsync<Guid>(
            new CommandDefinition(
                sql,
                new { VendorBranchIds = ids },
                cancellationToken: cancellationToken))).AsList();
    }
}
