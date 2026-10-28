using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Customers;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

internal static class StoreAvailabilityScope
{
    public static async Task<Result<IReadOnlyList<Guid>>> ResolveVendorBranchIdsAsync(
        IStoreVendorBranchClient storeVendorBranches,
        Guid storeId,
        Guid? explicitBranch,
        CancellationToken cancellationToken)
    {
        if (explicitBranch is Guid branch && branch != Guid.Empty)
        {
            return new[] { branch };
        }

        Result<IReadOnlyList<Guid>> branches = await storeVendorBranches.GetVendorBranchIdsAsync(
            storeId,
            cancellationToken);
        if (branches.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(branches.Error);
        }

        return branches.Value.Where(id => id != Guid.Empty).Distinct().ToArray();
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
              AND w.VendorBranchId IN @VendorBranchIds;
            """;

        return (await connection.QueryAsync<Guid>(
            new CommandDefinition(
                sql,
                new { VendorBranchIds = ids },
                cancellationToken: cancellationToken))).AsList();
    }
}
