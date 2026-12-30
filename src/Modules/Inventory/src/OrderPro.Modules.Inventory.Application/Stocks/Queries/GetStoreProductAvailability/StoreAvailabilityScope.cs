using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

internal static class StoreAvailabilityScope
{
    public static async Task<Result<IReadOnlyList<Guid>>> ResolveVendorBranchIdsAsync(
        ICustomerApi customerApi,
        Guid storeId,
        Guid? explicitBranch,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<CustomerStoreVendorBranch>> mappings =
            await customerApi.GetStoreVendorBranchesAsync(storeId, cancellationToken);
        if (mappings.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(mappings.Error);
        }

        Guid[] branches = [.. mappings.Value.Select(branch => branch.VendorBranchId).Where(id => id != Guid.Empty).Distinct()];
        if (explicitBranch is not Guid branch || branch == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<Guid>>(StockErrors.BranchRequired);
        }

        return branches.Contains(branch)
            ? Result.Success<IReadOnlyList<Guid>>([branch])
            : Result.Failure<IReadOnlyList<Guid>>(StockErrors.BranchUnauthorized);
    }

    public static async Task<Result<IReadOnlyDictionary<Guid, Guid>>> ResolveProductBranchesAsync(
        ICatalogApi catalogApi,
        ICustomerApi customerApi,
        Guid storeId,
        IReadOnlyList<Guid> productIds,
        Guid? explicitBranch,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<CustomerStoreVendorBranch>> mappings =
            await customerApi.GetStoreVendorBranchesAsync(storeId, cancellationToken);
        if (mappings.IsFailure)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, Guid>>(mappings.Error);
        }

        CustomerStoreVendorBranch[] assigned =
        [
            .. mappings.Value.Where(branch => branch.VendorBranchId != Guid.Empty && branch.VendorId != Guid.Empty)
        ];

        Guid? requiredVendor = null;
        if (explicitBranch is Guid branch && branch != Guid.Empty)
        {
            CustomerStoreVendorBranch[] selected = [.. assigned.Where(item => item.VendorBranchId == branch)];
            if (selected.Length == 0)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, Guid>>(StockErrors.BranchUnauthorized);
            }

            Guid[] vendors = [.. selected.Select(item => item.VendorId).Distinct()];
            if (vendors.Length != 1)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, Guid>>(StockErrors.BranchAmbiguous);
            }

            requiredVendor = vendors[0];
        }

        Result<IReadOnlyList<CatalogProductLookupItem>> products =
            await catalogApi.LookupProductsResultAsync(productIds, cancellationToken);
        if (products.IsFailure)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, Guid>>(products.Error);
        }

        var byId = products.Value
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());
        var resolved = new Dictionary<Guid, Guid>();
        foreach (Guid productId in productIds.Where(id => id != Guid.Empty).Distinct())
        {
            if (!byId.TryGetValue(productId, out CatalogProductLookupItem? product)
                || product.VendorId is not Guid vendorId
                || vendorId == Guid.Empty
                || !product.IsActive)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, Guid>>(StockErrors.BranchRequired);
            }

            if (requiredVendor is Guid expected && vendorId != expected)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, Guid>>(StockErrors.BranchUnauthorized);
            }

            Guid[] vendorBranches =
            [
                .. assigned.Where(item => item.VendorId == vendorId).Select(item => item.VendorBranchId).Distinct()
            ];
            if (vendorBranches.Length == 0)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, Guid>>(StockErrors.BranchUnauthorized);
            }

            if (vendorBranches.Length != 1)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, Guid>>(StockErrors.BranchAmbiguous);
            }

            if (explicitBranch is Guid requested && requested != Guid.Empty && vendorBranches[0] != requested)
            {
                return Result.Failure<IReadOnlyDictionary<Guid, Guid>>(StockErrors.BranchUnauthorized);
            }

            resolved[productId] = vendorBranches[0];
        }

        return resolved;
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
            SELECT 
                w.Id
            FROM [inventory].Warehouses AS w
            WHERE w.IsActive = 1
              AND w.IsDistributorManaged = 1
              AND w.VendorBranchId IN @VendorBranchIds
            ORDER BY w.Id;
            """;

        return (await connection.QueryAsync<Guid>(
            new CommandDefinition(
                sql,
                new { VendorBranchIds = ids },
                cancellationToken: cancellationToken))).AsList();
    }
}
