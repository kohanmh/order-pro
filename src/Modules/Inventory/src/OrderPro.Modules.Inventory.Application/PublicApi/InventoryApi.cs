using OrderPro.BuildingBlocks.Application.Composition;
using System.Data.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Application.PublicApi;

[ModulePublicApi(typeof(IInventoryAvailabilityApi))]
internal sealed class InventoryApi(ISender sender, ILogger<InventoryApi> logger) : IInventoryAvailabilityApi
{
    public async Task<Result<decimal>> GetAvailableQuantityAsync(
        Guid productId,
        Guid storeId,
        Guid? vendorBranchId = null,
        CancellationToken cancellationToken = default)
    {
        if (vendorBranchId is not Guid branch || branch == Guid.Empty)
        {
            return Result.Failure<decimal>(StockErrors.BranchRequired);
        }

        Result<StoreProductAvailabilityResponse> result = await sender.Send(
            new GetStoreProductAvailabilityQuery(productId, storeId, branch),
            cancellationToken);

        return result.IsFailure
            ? Result.Failure<decimal>(result.Error)
            : Result.Success(result.Value.Available);
    }

    public async Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
        Guid storeId,
        IReadOnlyList<InventoryBranchProductScope> branchProducts,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyDictionary<InventoryAvailabilityKey, bool>> result =
            await GetPositiveStockMapResultAsync(storeId, branchProducts, cancellationToken);
        if (result.IsFailure)
        {
            return new Dictionary<Guid, bool>();
        }

        var merged = new Dictionary<Guid, bool>();
        var branches = new Dictionary<Guid, HashSet<Guid>>();
        foreach ((InventoryAvailabilityKey key, bool available) in result.Value)
        {
            if (!branches.TryGetValue(key.ProductId, out HashSet<Guid>? seen))
            {
                seen = [];
                branches[key.ProductId] = seen;
            }

            seen.Add(key.VendorBranchId);
            merged[key.ProductId] = seen.Count == 1 && available;
        }

        return merged;
    }

    public async Task<Result<IReadOnlyDictionary<InventoryAvailabilityKey, bool>>> GetPositiveStockMapResultAsync(
        Guid storeId,
        IReadOnlyList<InventoryBranchProductScope> branchProducts,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty)
        {
            return Result.Success<IReadOnlyDictionary<InventoryAvailabilityKey, bool>>(
                new Dictionary<InventoryAvailabilityKey, bool>());
        }

        InventoryBranchProductScope[] scopes = NormalizeScopes(branchProducts);
        if (scopes.Length == 0)
        {
            return Result.Success<IReadOnlyDictionary<InventoryAvailabilityKey, bool>>(
                new Dictionary<InventoryAvailabilityKey, bool>());
        }

        var keys = new List<InventoryAvailabilityKey>();
        var minimums = new Dictionary<InventoryAvailabilityKey, int>();
        foreach (InventoryBranchProductScope scope in scopes)
        {
            foreach (Guid productId in scope.ProductIds)
            {
                var key = new InventoryAvailabilityKey(productId, scope.VendorBranchId);
                keys.Add(key);
                minimums[key] = scope.MinimumQuantities?.GetValueOrDefault(productId) ?? 0;
            }
        }

        InventoryAvailabilityLookup lookup = await LookupAvailableQuantitiesAsync(storeId, keys, cancellationToken);
        if (lookup.FailedKeys.Count > 0)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "InventoryApi storefront stock lookup failed for {FailedCount} keys",
                    lookup.FailedKeys.Count);
            }

            return Result.Failure<IReadOnlyDictionary<InventoryAvailabilityKey, bool>>(
                StockErrors.InvalidOperation);
        }

        var map = new Dictionary<InventoryAvailabilityKey, bool>();
        foreach (InventoryAvailabilityKey key in keys.Distinct())
        {
            if (!lookup.Quantities.TryGetValue(key, out decimal available))
            {
                return Result.Failure<IReadOnlyDictionary<InventoryAvailabilityKey, bool>>(
                    StockErrors.InvalidOperation);
            }

            int minimum = minimums.GetValueOrDefault(key);
            map[key] = available > 0 && available >= minimum;
        }

        return map;
    }

    public async Task<Result<IReadOnlyDictionary<Guid, decimal>>> GetAvailableQuantitiesAsync(
        Guid storeId,
        Guid branchId,
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        if (branchId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, decimal>>(StockErrors.BranchRequired);
        }

        var quantities = new Dictionary<Guid, decimal>();
        foreach (Guid[] batch in productIds.Where(id => id != Guid.Empty).Distinct().Chunk(500))
        {
            try
            {
                Result<IReadOnlyList<StoreProductAvailabilityResponse>> result = await sender.Send(
                    new GetStoreProductsAvailabilityQuery(storeId, batch, branchId),
                    cancellationToken);
                if (result.IsFailure)
                {
                    return Result.Failure<IReadOnlyDictionary<Guid, decimal>>(result.Error);
                }

                foreach (StoreProductAvailabilityResponse row in result.Value)
                {
                    quantities[row.ProductId] = row.Available;
                }
            }
            catch (Exception exception) when (exception is DbException or HttpRequestException or TimeoutException)
            {
                logger.LogWarning(exception, "Could not read reservation stock for branch {VendorBranchId}", branchId);
                return Result.Failure<IReadOnlyDictionary<Guid, decimal>>(StockErrors.InvalidOperation);
            }
        }

        return quantities;
    }

    public async Task<InventoryAvailabilityLookup> LookupAvailableQuantitiesAsync(
        Guid storeId,
        IReadOnlyCollection<InventoryAvailabilityKey> keys,
        CancellationToken cancellationToken = default)
    {
        var quantities = new Dictionary<InventoryAvailabilityKey, decimal>();
        var failed = new HashSet<InventoryAvailabilityKey>();
        var failures = new Dictionary<InventoryAvailabilityKey, Error>();
        InventoryAvailabilityKey[] distinct =
        [
            .. keys
                .Where(key => key.ProductId != Guid.Empty && key.VendorBranchId != Guid.Empty)
                .Distinct()
        ];
        foreach (InventoryAvailabilityKey invalid in keys.Where(key =>
                     key.ProductId == Guid.Empty || key.VendorBranchId == Guid.Empty))
        {
            failed.Add(invalid);
        }

        const int batchSize = 500;
        int batchCount = 0;
        foreach (IGrouping<Guid, InventoryAvailabilityKey> branchGroup in distinct.GroupBy(key => key.VendorBranchId))
        {
            Guid[] productIds = [.. branchGroup.Select(key => key.ProductId).Distinct()];
            foreach (Guid[] batch in productIds.Chunk(batchSize))
            {
                batchCount++;
                try
                {
                    Result<IReadOnlyList<StoreProductAvailabilityResponse>> result = await sender.Send(
                        new GetStoreProductsAvailabilityQuery(storeId, batch, branchGroup.Key),
                        cancellationToken);
                    if (result.IsFailure)
                    {
                        foreach (Guid productId in batch)
                        {
                            var failedKey = new InventoryAvailabilityKey(productId, branchGroup.Key);
                            failed.Add(failedKey);
                            failures[failedKey] = result.Error;
                        }

                        continue;
                    }

                    var byProduct = result.Value
                        .Where(row => row.ProductId != Guid.Empty
                            && (row.VendorBranchId is null || row.VendorBranchId == branchGroup.Key))
                        .GroupBy(row => row.ProductId)
                        .ToDictionary(group => group.Key, group => group.First().Available);
                    foreach (Guid productId in batch)
                    {
                        var key = new InventoryAvailabilityKey(productId, branchGroup.Key);
                        if (byProduct.TryGetValue(productId, out decimal available))
                        {
                            quantities[key] = available;
                        }
                        else
                        {
                            failed.Add(key);
                        }
                    }
                }
                catch (Exception exception) when (exception is DbException or HttpRequestException or TimeoutException)
                {
                    logger.LogWarning(
                        exception,
                        "Could not read available stock for branch {VendorBranchId}",
                        branchGroup.Key);
                    foreach (Guid productId in batch)
                    {
                        var failedKey = new InventoryAvailabilityKey(productId, branchGroup.Key);
                        failed.Add(failedKey);
                        failures[failedKey] = StockErrors.InvalidOperation;
                    }
                }
            }
        }

        return new InventoryAvailabilityLookup(quantities, failed) { BatchCount = batchCount, Failures = failures };
    }

    private static InventoryBranchProductScope[] NormalizeScopes(
        IReadOnlyList<InventoryBranchProductScope> branchProducts) =>
    [
        .. (branchProducts ?? [])
            .Where(scope => scope.VendorBranchId != Guid.Empty && scope.ProductIds is not null)
            .GroupBy(scope => scope.VendorBranchId)
            .Select(group =>
            {
                var minimums = group.SelectMany(scope => scope.ProductIds
                        .Where(id => id != Guid.Empty)
                        .Select(id => (Id: id, Minimum: scope.MinimumQuantities?.GetValueOrDefault(id) ?? 0)))
                    .GroupBy(item => item.Id)
                    .ToDictionary(items => items.Key, items => items.Min(item => item.Minimum));
                return new InventoryBranchProductScope(group.Key, [.. minimums.Keys])
                {
                    MinimumQuantities = minimums
                };
            })
            .Where(scope => scope.ProductIds.Count > 0)
    ];
}
