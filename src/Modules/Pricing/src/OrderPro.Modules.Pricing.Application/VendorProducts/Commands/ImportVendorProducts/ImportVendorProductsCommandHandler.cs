using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ImportVendorProducts;

internal sealed class ImportVendorProductsCommandHandler(
    IVendorProductCommandRepository vendorProductRepository,
    IVendorBranchCommandRepository vendorBranchRepository,
    ICatalogProductDirectoryApi catalogApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ImportVendorProductsCommand, ImportVendorProductsResult>
{
    public async Task<Result<ImportVendorProductsResult>> Handle(
        ImportVendorProductsCommand request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ImportVendorProductItem> items = request.Items;
        if (items.Count == 0)
        {
            return Result.Failure<ImportVendorProductsResult>(VendorProductErrors.EmptySelection);
        }

        DateTime now = dateTimeProvider.UtcNow;
        var results = new ImportVendorProductItemResult[items.Count];

        Guid[] ids = [.. items.Select(item => item.Id).Distinct()];
        (Guid VendorBranchId, Guid ProductId)[] pairs =
        [
            .. items.Select(item => (item.VendorBranchId, item.ProductId)).Distinct()
        ];
        Guid[] branchIds = [.. items.Select(item => item.VendorBranchId).Distinct()];

        var byId = (await vendorProductRepository.GetByIdsForUpdateAsync(ids, cancellationToken))
            .ToDictionary(x => x.Id);

        var byPair = (await vendorProductRepository.GetByBranchProductPairsForUpdateAsync(pairs, cancellationToken))
            .GroupBy(x => (x.VendorBranchId, x.ProductId))
            .ToDictionary(g => g.Key, g => g.First());

        foreach (VendorProduct offer in byPair.Values)
        {
            byId.TryAdd(offer.Id, offer);
        }

        var pairOwners = new Dictionary<(Guid VendorBranchId, Guid ProductId), Guid>(
            await vendorProductRepository.GetPairOwnersAsync(pairs, cancellationToken));

        var vendorIdByBranchId =
            (await vendorBranchRepository.GetByIdsAsync(branchIds, cancellationToken))
            .ToDictionary(branch => branch.Id, branch => branch.VendorId);

        var productOwners = new Dictionary<Guid, Guid?>();
        foreach (Guid[] batch in items
            .Where(item => item.Action != ImportVendorProductActions.Archive)
            .Select(item => item.ProductId)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Chunk(500))
        {
            IReadOnlyList<CatalogProductLookupItem> products =
                await catalogApi.LookupProductsAsync(batch, cancellationToken);
            foreach (CatalogProductLookupItem product in products)
            {
                productOwners[product.Id] = product.VendorId;
            }
        }

        var claimedPairs = new HashSet<(Guid VendorBranchId, Guid ProductId)>();
        var writtenIndexes = new List<int>();

        for (int i = 0; i < items.Count; i++)
        {
            ImportVendorProductItem item = items[i];
            Result<bool> apply = item.Action == ImportVendorProductActions.Archive
                ? ApplyArchive(item, byId, byPair, vendorIdByBranchId, now)
                : ApplyUpsert(
                    item,
                    byId,
                    byPair,
                    pairOwners,
                    claimedPairs,
                    vendorIdByBranchId,
                    productOwners,
                    now);

            if (apply.IsFailure)
            {
                results[i] = new ImportVendorProductItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[i] = new ImportVendorProductItemResult(item.Id, true);
            if (apply.Value)
            {
                writtenIndexes.Add(i);
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return new ImportVendorProductsResult(results);
        }

        Result saveResult = await unitOfWork.SaveAsync(
            VendorProductErrors.ConcurrencyConflict,
            VendorProductErrors.AlreadyExists,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            foreach (int index in writtenIndexes)
            {
                results[index] = new ImportVendorProductItemResult(
                    items[index].Id,
                    false,
                    saveResult.Error.Code);
            }
        }

        return new ImportVendorProductsResult(results);
    }

    private Result<bool> ApplyArchive(
        ImportVendorProductItem item,
        Dictionary<Guid, VendorProduct> byId,
        Dictionary<(Guid VendorBranchId, Guid ProductId), VendorProduct> byPair,
        Dictionary<Guid, Guid> vendorIdByBranchId,
        DateTime now)
    {
        VendorProduct? offer = FindExisting(item, byId, byPair);
        if (offer is null)
        {
            return false;
        }

        if (!vendorIdByBranchId.TryGetValue(offer.VendorBranchId, out Guid vendorId))
        {
            return Result.Failure<bool>(VendorBranchErrors.NotFound(offer.VendorBranchId));
        }

        vendorProductRepository.SetOriginalRowVersion(offer, offer.RowVersion);
        offer.Archive(vendorId, now);
        return true;
    }

    private Result<bool> ApplyUpsert(
        ImportVendorProductItem item,
        Dictionary<Guid, VendorProduct> byId,
        Dictionary<(Guid VendorBranchId, Guid ProductId), VendorProduct> byPair,
        Dictionary<(Guid VendorBranchId, Guid ProductId), Guid> pairOwners,
        HashSet<(Guid VendorBranchId, Guid ProductId)> claimedPairs,
        Dictionary<Guid, Guid> vendorIdByBranchId,
        Dictionary<Guid, Guid?> productOwners,
        DateTime now)
    {
        if (!vendorIdByBranchId.TryGetValue(item.VendorBranchId, out Guid vendorId))
        {
            return Result.Failure<bool>(VendorBranchErrors.NotFound(item.VendorBranchId));
        }

        if (!productOwners.TryGetValue(item.ProductId, out Guid? productVendorId))
        {
            return Result.Failure<bool>(VendorProductErrors.CatalogProductNotFound(item.ProductId));
        }

        Result ownership = VendorProductOwnership.Ensure(productVendorId, vendorId);
        if (ownership.IsFailure)
        {
            return Result.Failure<bool>(ownership.Error);
        }

        int? minimumQuantity = item.MinimumQuantity is > 0 ? item.MinimumQuantity : null;
        (Guid VendorBranchId, Guid ProductId) pair = (item.VendorBranchId, item.ProductId);

        VendorProduct? existing = FindExisting(item, byId, byPair);
        if (existing is not null)
        {
            if (IsTakenByOther(pairOwners, pair, existing.Id) || !claimedPairs.Add(pair))
            {
                return Result.Failure<bool>(VendorProductErrors.AlreadyExists);
            }

            Result configure = existing.Configure(
                item.VendorBranchId,
                vendorId,
                item.ProductId,
                item.VendorSku,
                minimumQuantity,
                item.IsActive,
                now);

            if (configure.IsFailure)
            {
                return Result.Failure<bool>(configure.Error);
            }

            vendorProductRepository.SetOriginalRowVersion(existing, existing.RowVersion);
            pairOwners[pair] = existing.Id;
            byId[existing.Id] = existing;
            byPair[pair] = existing;
            return true;
        }

        if (IsTakenByOther(pairOwners, pair, item.Id) || !claimedPairs.Add(pair))
        {
            return Result.Failure<bool>(VendorProductErrors.AlreadyExists);
        }

        Result<VendorProduct> createResult = VendorProduct.Create(
            item.Id,
            item.VendorBranchId,
            vendorId,
            item.ProductId,
            item.VendorSku,
            minimumQuantity,
            item.IsActive,
            now);

        if (createResult.IsFailure)
        {
            return Result.Failure<bool>(createResult.Error);
        }

        VendorProduct offer = createResult.Value;
        vendorProductRepository.Add(offer);
        byId[offer.Id] = offer;
        byPair[pair] = offer;
        pairOwners[pair] = offer.Id;
        return true;
    }

    private static VendorProduct? FindExisting(
        ImportVendorProductItem item,
        Dictionary<Guid, VendorProduct> byId,
        Dictionary<(Guid VendorBranchId, Guid ProductId), VendorProduct> byPair)
    {
        if (byId.TryGetValue(item.Id, out VendorProduct? byMembershipId))
        {
            return byMembershipId;
        }

        return byPair.TryGetValue((item.VendorBranchId, item.ProductId), out VendorProduct? byMembershipPair)
            ? byMembershipPair
            : null;
    }

    private static bool IsTakenByOther(
        Dictionary<(Guid VendorBranchId, Guid ProductId), Guid> owners,
        (Guid VendorBranchId, Guid ProductId) key,
        Guid selfId) =>
        owners.TryGetValue(key, out Guid ownerId) && ownerId != selfId;
}
