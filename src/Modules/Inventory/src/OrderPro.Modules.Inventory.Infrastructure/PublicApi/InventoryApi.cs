using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Infrastructure.PublicApi;

internal sealed class InventoryApi(ISender sender, ILogger<InventoryApi> logger) : IInventoryApi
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
                .Select(group => new InventoryBranchProductScope(
                    group.Key,
                    [.. group.SelectMany(scope => scope.ProductIds).Where(id => id != Guid.Empty).Distinct()]))
                .Where(scope => scope.ProductIds.Count > 0)
        ];
        if (scopes.Length == 0)
        {
            return new Dictionary<Guid, bool>();
        }

        const int chunkSize = 500;
        var requests = new List<(Guid VendorBranchId, Guid[] ProductIds)>();
        foreach (InventoryBranchProductScope scope in scopes)
        {
            for (int offset = 0; offset < scope.ProductIds.Count; offset += chunkSize)
            {
                requests.Add((
                    scope.VendorBranchId,
                    scope.ProductIds.Skip(offset).Take(chunkSize).ToArray()));
            }
        }

        IReadOnlyDictionary<Guid, bool>[] chunks = await Task.WhenAll(
            requests.Select(request => FetchChunkAsync(
                storeId,
                request.ProductIds,
                request.VendorBranchId,
                cancellationToken)));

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

    private async Task<IReadOnlyDictionary<Guid, bool>> FetchChunkAsync(
        Guid storeId,
        IReadOnlyList<Guid> productIds,
        Guid vendorBranchId,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<StoreProductAvailabilityResponse>> result = await sender.Send(
            new GetStoreProductsAvailabilityQuery(storeId, productIds, vendorBranchId),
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

            return productIds.ToDictionary(id => id, _ => false);
        }

        return result.Value
            .Where(row => row.ProductId != Guid.Empty)
            .GroupBy(row => row.ProductId)
            .ToDictionary(group => group.Key, group => group.First().Available > 0);
    }
}
