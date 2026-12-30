using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Application.Customers.Commands.Import;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;

internal sealed class ImportStoreVendorBranchesCommandHandler(
    IStoreCommandRepository storeRepository,
    IPricingClient pricingClient,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions,
    IBusinessIdempotency<CustomersWriteModule> idempotency,
    ICustomersBulkImportSession importSession) : ICommandHandler<ImportStoreVendorBranchesCommand, ImportStoreVendorBranchesResult>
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

        // Cross-module lookups stay outside the write transaction. Completed or conflicting
        // keys do not require a fresh Pricing response. Reservation is still authoritative.
        var branchIds = new HashSet<Guid>();
        foreach (ImportStoreVendorBranchItem item in items.Where(item => item.Action != ImportStoreVendorBranchActions.Archive))
        {
            IdempotencyInspection<Result> inspection = await idempotency.InspectAsync(CustomersOperations.ImportStoreVendorBranch(item), cancellationToken);
            if (!inspection.HasResult)
            {
                branchIds.Add(item.VendorBranchId);
            }
        }
        IReadOnlyList<VendorBranchLookup> branchLookups = branchIds.Count == 0
            ? [] : await pricingClient.GetVendorBranchesAsync([.. branchIds], cancellationToken);
        var ownersByBranch = branchLookups.ToDictionary(branch => branch.Id, branch => branch.VendorId);
        using IDisposable chunkSession = importSession.BeginChunk();
        var stagedIndexes = new List<int>();
        Result committed = await CustomerWriteErrors.MapAsync(ct => transactions.ExecuteAsync(unitOfWork, async token =>
        {
            stagedIndexes.Clear();
            return await StageAsync(items, results, ownersByBranch, stagedIndexes, token);
        }, TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: ct), StoreErrors.ConcurrencyConflict,
            CustomerWriteErrors.StoreVendorBranch, StoreErrors.VendorAlreadyHasBranch, cancellationToken);
        if (committed.IsFailure)
        {
            foreach (int index in stagedIndexes)
            {
                results[index] = new ImportStoreVendorBranchItemResult(items[index].Id, false, committed.Error.Code);
            }
        }
        return new ImportStoreVendorBranchesResult(results);
    }

    private async Task<Result> StageAsync(IReadOnlyList<ImportStoreVendorBranchItem> items, ImportStoreVendorBranchItemResult[] results,
        Dictionary<Guid, Guid> ownersByBranch, List<int> stagedIndexes, CancellationToken cancellationToken)
    {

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

        var byStoreVendor = new Dictionary<(Guid StoreId, Guid VendorId), StoreVendorBranch>();
        foreach (Guid storeId in storeIds.Where(existingStoreIds.Contains))
        {
            foreach (StoreVendorBranch mapping in await storeRepository.ListVendorBranchesAsync(storeId, cancellationToken))
            {
                byStoreVendor.TryAdd((mapping.StoreId, mapping.VendorId), mapping);
            }
        }

        var claimedPairs = new HashSet<(Guid StoreId, Guid VendorBranchId)>();
        var batch = new IdempotencyBatch<CustomersWriteModule>();
        for (int i = 0; i < items.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ImportStoreVendorBranchItem item = items[i];
            IdempotencyBatchResult<Result> outcome = await idempotency.ExecuteAsync(CustomersOperations.ImportStoreVendorBranch(item), batch, _ =>
            {
                Result<bool> apply = item.Action == ImportStoreVendorBranchActions.Archive
                    ? ApplyArchive(item, byId, byPair, byStoreVendor)
                    : ApplyUpsert(item, byId, byPair, byStoreVendor, ownersByBranch, existingStoreIds, claimedPairs);
                return Task.FromResult(apply.IsFailure ? Result.Failure(apply.Error) : Result.Success());
            }, cancellationToken);
            results[i] = outcome.Outcome.IsSuccess
                ? new ImportStoreVendorBranchItemResult(item.Id, true)
                : new ImportStoreVendorBranchItemResult(item.Id, false, outcome.Outcome.Error.Code);
            if (outcome.RequiresCommit)
            {
                stagedIndexes.Add(i);
            }
        }
        return Result.Success();
    }

    private Result<bool> ApplyArchive(
        ImportStoreVendorBranchItem item,
        Dictionary<Guid, StoreVendorBranch> byId,
        Dictionary<(Guid StoreId, Guid VendorBranchId), StoreVendorBranch> byPair,
        Dictionary<(Guid StoreId, Guid VendorId), StoreVendorBranch> byStoreVendor)
    {
        StoreVendorBranch? mapping = FindExisting(item, byId, byPair);
        if (mapping is null)
        {
            return false;
        }

        storeRepository.RemoveVendorBranch(mapping);
        byId.Remove(mapping.Id);
        byPair.Remove((mapping.StoreId, mapping.VendorBranchId));
        byStoreVendor.Remove((mapping.StoreId, mapping.VendorId));
        return true;
    }

    private Result<bool> ApplyUpsert(
        ImportStoreVendorBranchItem item,
        Dictionary<Guid, StoreVendorBranch> byId,
        Dictionary<(Guid StoreId, Guid VendorBranchId), StoreVendorBranch> byPair,
        Dictionary<(Guid StoreId, Guid VendorId), StoreVendorBranch> byStoreVendor,
        Dictionary<Guid, Guid> ownersByBranch,
        IReadOnlySet<Guid> existingStoreIds,
        HashSet<(Guid StoreId, Guid VendorBranchId)> claimedPairs)
    {
        if (!ownersByBranch.TryGetValue(item.VendorBranchId, out Guid actualVendorId)
            || actualVendorId != item.VendorId)
        {
            return Result.Failure<bool>(StoreErrors.VendorBranchMismatch);
        }

        if (FindExisting(item, byId, byPair) is StoreVendorBranch existing)
        {
            if (existing.StoreId == item.StoreId && existing.VendorId == actualVendorId
                && existing.VendorBranchId == item.VendorBranchId)
            {
                return false;
            }

            return Result.Failure<bool>(StoreErrors.VendorAlreadyHasBranch);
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

        if (byStoreVendor.ContainsKey((item.StoreId, actualVendorId)))
        {
            return Result.Failure<bool>(StoreErrors.VendorAlreadyHasBranch);
        }

        Result<StoreVendorBranch> create = StoreVendorBranch.Create(
            item.Id,
            item.StoreId,
            item.VendorId,
            item.VendorBranchId,
            actualVendorId);

        if (create.IsFailure)
        {
            return Result.Failure<bool>(create.Error);
        }

        StoreVendorBranch mapping = create.Value;
        storeRepository.InsertVendorBranch(mapping);
        byId[mapping.Id] = mapping;
        byPair[pair] = mapping;
        byStoreVendor[(item.StoreId, actualVendorId)] = mapping;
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
