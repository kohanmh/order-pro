using System.Data.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Application.PublicApi;

internal sealed class InventoryApi(ISender sender, ILogger<InventoryApi> logger) : IInventoryAvailabilityApi
{
    public async Task<Result<decimal>> GetAvailableQuantityAsync(
        Guid productId,
        Guid storeId,
        Guid? vendorBranchId = null,
        CancellationToken cancellationToken = default)
    {
        Result<StoreProductAvailabilityResponse> result = await sender.Send(
            new GetStoreProductAvailabilityQuery(productId, storeId, vendorBranchId),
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
        if (storeId == Guid.Empty)
        {
            return new Dictionary<Guid, bool>();
        }

        InventoryBranchProductScope[] scopes =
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
        if (scopes.Length == 0)
        {
            return new Dictionary<Guid, bool>();
        }

        const int chunkSize = 500;
        var requests = new List<InventoryBranchProductScope>();
        foreach (InventoryBranchProductScope scope in scopes)
        {
            for (int offset = 0; offset < scope.ProductIds.Count; offset += chunkSize)
            {
                requests.Add(new InventoryBranchProductScope(
                    scope.VendorBranchId,
                    scope.ProductIds.Skip(offset).Take(chunkSize).ToArray())
                {
                    MinimumQuantities = scope.MinimumQuantities
                });
            }
        }

        IReadOnlyDictionary<Guid, bool>[] chunks = await Task.WhenAll(
            requests.Select(request => FetchChunkAsync(storeId, request, cancellationToken)));

        var merged = scopes
            .SelectMany(scope => scope.ProductIds)
            .Distinct()
            .ToDictionary(productId => productId, _ => false);
        foreach (IReadOnlyDictionary<Guid, bool> chunk in chunks)
        {
            foreach ((Guid productId, bool available) in chunk)
            {
                merged[productId] = merged.GetValueOrDefault(productId) || available;
            }
        }

        return merged;
    }

    public async Task<Result<IReadOnlyDictionary<Guid, decimal>>> GetAvailableQuantitiesAsync(
        Guid storeId,
        Guid branchId,
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        var quantities = new Dictionary<Guid, decimal>();
        foreach (Guid[] batch in productIds.Distinct().Chunk(500))
        {
            try
            {
                Result<IReadOnlyList<StoreProductAvailabilityResponse>> result = await sender.Send(
                    new GetStoreProductsAvailabilityQuery(storeId, batch, branchId, ForReservation: true), cancellationToken);
                if (result.IsFailure)
                {
                    continue;
                }

                foreach (StoreProductAvailabilityResponse row in result.Value)
                {
                    quantities[row.ProductId] = row.Available;
                }
            }
            catch (Exception exception) when (exception is DbException or HttpRequestException or TimeoutException)
            {
                logger.LogWarning(exception, "Could not read reservation stock for branch {VendorBranchId}", branchId);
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
                            failed.Add(new InventoryAvailabilityKey(productId, branchGroup.Key));
                        }

                        continue;
                    }

                    var byProduct = result.Value
                        .Where(row => row.ProductId != Guid.Empty)
                        .GroupBy(row => row.ProductId)
                        .ToDictionary(group => group.Key, group => group.First().Available);
                    foreach (Guid productId in batch)
                    {
                        var key = new InventoryAvailabilityKey(productId, branchGroup.Key);
                        quantities[key] = byProduct.TryGetValue(productId, out decimal available)
                            ? available
                            : 0m;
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
                        failed.Add(new InventoryAvailabilityKey(productId, branchGroup.Key));
                    }
                }
            }
        }

        return new InventoryAvailabilityLookup(quantities, failed) { BatchCount = batchCount };
    }

    private async Task<IReadOnlyDictionary<Guid, bool>> FetchChunkAsync(
        Guid storeId,
        InventoryBranchProductScope scope,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<StoreProductAvailabilityResponse>> result = await sender.Send(
            new GetStoreProductsAvailabilityQuery(storeId, scope.ProductIds, scope.VendorBranchId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "InventoryApi GetPositiveStockMapAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return scope.ProductIds.ToDictionary(id => id, _ => false);
        }

        return result.Value
            .Where(row => row.ProductId != Guid.Empty)
            .ToDictionary(row => row.ProductId, row => row.Available > 0
                && row.Available >= (scope.MinimumQuantities?.GetValueOrDefault(row.ProductId) ?? 0));
    }
}
