using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;

internal sealed class ImportStoreVendorBranchesCommandHandler(
    IStoreRepository storeRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<ImportStoreVendorBranchesCommand, ImportStoreVendorBranchesResult>
{
    public async Task<Result<ImportStoreVendorBranchesResult>> Handle(
        ImportStoreVendorBranchesCommand request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ImportStoreVendorBranchItem> items = request.Items;
        if (items.Count == 0)
        {
            return Result.Failure<ImportStoreVendorBranchesResult>(StoreErrors.VendorBranchEmptySelection);
        }

        var results = new ImportStoreVendorBranchItemResult[items.Count];

        Guid[] ids = [.. items.Select(item => item.Id).Distinct()];
        (Guid StoreId, Guid VendorBranchId)[] pairs =
        [
            .. items.Select(item => (item.StoreId, item.VendorBranchId)).Distinct()
        ];
        Guid[] storeIds = [.. items.Select(item => item.StoreId).Distinct()];

        var byId = (await storeRepository.GetVendorBranchesByIdsAsync(ids, cancellationToken))
            .ToDictionary(x => x.Id);

        var byPair = (await storeRepository.GetVendorBranchesByPairsAsync(pairs, cancellationToken))
            .GroupBy(x => (x.StoreId, x.VendorBranchId))
            .ToDictionary(g => g.Key, g => g.First());

        foreach (StoreVendorBranch mapping in byPair.Values)
        {
            byId.TryAdd(mapping.Id, mapping);
        }

        IReadOnlySet<Guid> existingStoreIds =
            await storeRepository.GetExistingIdsAsync(storeIds, cancellationToken);

        var claimedPairs = new HashSet<(Guid StoreId, Guid VendorBranchId)>();
        var writtenIndexes = new List<int>();

        for (int i = 0; i < items.Count; i++)
        {
            ImportStoreVendorBranchItem item = items[i];
            Result<bool> apply = item.Action == ImportStoreVendorBranchActions.Archive
                ? ApplyArchive(item, byId, byPair)
                : ApplyUpsert(item, byId, byPair, existingStoreIds, claimedPairs);

            if (apply.IsFailure)
            {
                results[i] = new ImportStoreVendorBranchItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[i] = new ImportStoreVendorBranchItemResult(item.Id, true);
            if (apply.Value)
            {
                writtenIndexes.Add(i);
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return new ImportStoreVendorBranchesResult(results);
        }

        Result saveResult = await unitOfWork.SaveAsync(
            StoreErrors.ConcurrencyConflict,
            StoreErrors.VendorBranchAlreadyExists,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            foreach (int index in writtenIndexes)
            {
                results[index] = new ImportStoreVendorBranchItemResult(
                    items[index].Id,
                    false,
                    saveResult.Error.Code);
            }
        }

        return new ImportStoreVendorBranchesResult(results);
    }

    private Result<bool> ApplyArchive(
        ImportStoreVendorBranchItem item,
        Dictionary<Guid, StoreVendorBranch> byId,
        Dictionary<(Guid StoreId, Guid VendorBranchId), StoreVendorBranch> byPair)
    {
        StoreVendorBranch? mapping = FindExisting(item, byId, byPair);
        if (mapping is null)
        {
            return false;
        }

        storeRepository.RemoveVendorBranch(mapping);
        byId.Remove(mapping.Id);
        byPair.Remove((mapping.StoreId, mapping.VendorBranchId));
        return true;
    }

    private Result<bool> ApplyUpsert(
        ImportStoreVendorBranchItem item,
        Dictionary<Guid, StoreVendorBranch> byId,
        Dictionary<(Guid StoreId, Guid VendorBranchId), StoreVendorBranch> byPair,
        IReadOnlySet<Guid> existingStoreIds,
        HashSet<(Guid StoreId, Guid VendorBranchId)> claimedPairs)
    {
        if (FindExisting(item, byId, byPair) is not null)
        {
            return false;
        }

        if (!existingStoreIds.Contains(item.StoreId))
        {
            return Result.Failure<bool>(StoreErrors.NotFound(item.StoreId));
        }

        (Guid StoreId, Guid VendorBranchId) pair = (item.StoreId, item.VendorBranchId);
        if (!claimedPairs.Add(pair))
        {
            return Result.Failure<bool>(StoreErrors.VendorBranchAlreadyExists);
        }

        Result<StoreVendorBranch> create = StoreVendorBranch.Create(
            item.Id,
            item.StoreId,
            item.VendorId,
            item.VendorBranchId,
            item.VendorId);

        if (create.IsFailure)
        {
            return Result.Failure<bool>(create.Error);
        }

        StoreVendorBranch mapping = create.Value;
        storeRepository.InsertVendorBranch(mapping);
        byId[mapping.Id] = mapping;
        byPair[pair] = mapping;
        return true;
    }

    private static StoreVendorBranch? FindExisting(
        ImportStoreVendorBranchItem item,
        Dictionary<Guid, StoreVendorBranch> byId,
        Dictionary<(Guid StoreId, Guid VendorBranchId), StoreVendorBranch> byPair)
    {
        if (byId.TryGetValue(item.Id, out StoreVendorBranch? byMappingId))
        {
            return byMappingId;
        }

        return byPair.TryGetValue((item.StoreId, item.VendorBranchId), out StoreVendorBranch? byMappingPair)
            ? byMappingPair
            : null;
    }
}
