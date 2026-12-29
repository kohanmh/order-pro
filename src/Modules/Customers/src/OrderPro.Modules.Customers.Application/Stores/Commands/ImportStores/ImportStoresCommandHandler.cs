using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Application.Customers.Commands.Import;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;

internal sealed class ImportStoresCommandHandler(
    IStoreCommandRepository storeRepository,
    ICustomerCommandRepository customerRepository,
    ICityCommandRepository cityRepository,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ICustomersBulkImportSession importSession) : ICommandHandler<ImportStoresCommand, ImportStoresResult>
{
    private const int SaveChunkSize = 200;

    public async Task<Result<ImportStoresResult>> Handle(
        ImportStoresCommand request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ImportStoreItem> items = request.Items;
        if (items.Count == 0)
        {
            return Result.Failure<ImportStoresResult>(StoreErrors.EmptySelection);
        }

        DateTime now = dateTimeProvider.UtcNow;
        var results = new ImportStoreItemResult[items.Count];
        var claimedPairs = new HashSet<(Guid CustomerId, string Code)>();

        Guid[] allCustomerIds = [.. items.Select(item => item.CustomerId).Distinct()];
        IReadOnlySet<Guid> existingCustomerIds =
            await customerRepository.GetExistingIdsAsync(allCustomerIds, cancellationToken);

        for (int offset = 0; offset < items.Count; offset += SaveChunkSize)
        {
            int length = Math.Min(SaveChunkSize, items.Count - offset);
            await ProcessChunkAsync(
                items,
                offset,
                length,
                results,
                claimedPairs,
                existingCustomerIds,
                now,
                cancellationToken);
        }

        return new ImportStoresResult(results);
    }

    private async Task ProcessChunkAsync(
        IReadOnlyList<ImportStoreItem> items,
        int offset,
        int length,
        ImportStoreItemResult[] results,
        HashSet<(Guid CustomerId, string Code)> claimedPairs,
        IReadOnlySet<Guid> existingCustomerIds,
        DateTime now,
        CancellationToken cancellationToken)
    {
        using IDisposable chunkSession = importSession.BeginChunk();

        List<ImportStoreItem> chunk = [];
        List<int> chunkIndexes = [];
        for (int i = 0; i < length; i++)
        {
            int index = offset + i;
            chunk.Add(items[index]);
            chunkIndexes.Add(index);
        }

        Guid[] ids = [.. chunk.Select(item => item.Id).Distinct()];
        int[] cityIds = [.. chunk.Where(item => item.Action != ImportStoreActions.Archive)
            .Select(item => item.CityId).OfType<int>().Distinct()];
        IReadOnlySet<int> existingCityIds = cityIds.Length == 0
            ? new HashSet<int>()
            : await cityRepository.GetExistingIdsAsync(cityIds, cancellationToken);
        (Guid CustomerId, string Code)[] pairs =
        [
            .. chunk
                .Select(item => (item.CustomerId, item.Code.Trim()))
                .Where(pair => pair.Item2.Length > 0)
                .Distinct()
        ];

        var byId = (await storeRepository.GetByIdsForUpdateAsync(ids, cancellationToken))
            .ToDictionary(x => x.Id);

        var byPair = (await storeRepository.GetByCustomerCodePairsForUpdateAsync(pairs, cancellationToken))
            .GroupBy(x => (x.CustomerId, x.Code))
            .ToDictionary(g => g.Key, g => g.First());

        foreach (Store store in byPair.Values)
        {
            byId.TryAdd(store.Id, store);
        }

        var codeOwners = new Dictionary<(Guid CustomerId, string Code), Guid>(
            await storeRepository.GetCustomerCodeOwnersAsync(pairs, cancellationToken));

        var writtenIndexes = new List<int>();
        var newlyClaimedPairs = new List<(Guid CustomerId, string Code)>();

        for (int i = 0; i < chunk.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int index = chunkIndexes[i];
            ImportStoreItem item = chunk[i];
            int claimedBefore = claimedPairs.Count;

            Result<bool> apply = item.Action == ImportStoreActions.Archive
                ? ApplyArchive(item, byId, byPair, now)
                : ApplyUpsert(
                    item,
                    byId,
                    byPair,
                    codeOwners,
                    claimedPairs,
                    existingCustomerIds,
                    existingCityIds,
                    now);

            if (apply.IsFailure)
            {
                results[index] = new ImportStoreItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[index] = new ImportStoreItemResult(item.Id, true);
            if (apply.Value)
            {
                writtenIndexes.Add(index);
                if (claimedPairs.Count > claimedBefore)
                {
                    string code = item.Code.Trim();
                    if (code.Length > 0)
                    {
                        newlyClaimedPairs.Add((item.CustomerId, code));
                    }
                }
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return;
        }

        Result saveResult = await unitOfWork.SaveWithConcurrencyAsync(
            StoreErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);

        if (saveResult.IsSuccess)
        {
            return;
        }

        foreach ((Guid CustomerId, string Code) pair in newlyClaimedPairs)
        {
            claimedPairs.Remove(pair);
        }

        foreach (int index in writtenIndexes)
        {
            results[index] = new ImportStoreItemResult(
                items[index].Id,
                false,
                saveResult.Error.Code);
        }
    }

    private Result<bool> ApplyArchive(
        ImportStoreItem item,
        Dictionary<Guid, Store> byId,
        Dictionary<(Guid CustomerId, string Code), Store> byPair,
        DateTime now)
    {
        Store? store = FindExisting(item, byId, byPair);
        if (store is null)
        {
            return false;
        }

        storeRepository.SetOriginalRowVersion(store, store.RowVersion);
        store.SetActive(false, now);
        return true;
    }

    private Result<bool> ApplyUpsert(
        ImportStoreItem item,
        Dictionary<Guid, Store> byId,
        Dictionary<(Guid CustomerId, string Code), Store> byPair,
        Dictionary<(Guid CustomerId, string Code), Guid> codeOwners,
        HashSet<(Guid CustomerId, string Code)> claimedPairs,
        IReadOnlySet<Guid> existingCustomerIds,
        IReadOnlySet<int> existingCityIds,
        DateTime now)
    {
        string code = item.Code.Trim();
        if (code.Length == 0)
        {
            return Result.Failure<bool>(StoreErrors.CodeRequired);
        }

        if (!existingCustomerIds.Contains(item.CustomerId))
        {
            return Result.Failure<bool>(StoreErrors.CustomerNotFound);
        }

        if (item.CityId is int cityId && !existingCityIds.Contains(cityId))
        {
            return Result.Failure<bool>(StoreErrors.CityNotFound);
        }

        (Guid CustomerId, string Code) pair = (item.CustomerId, code);

        Store? existing = FindExisting(item, byId, byPair);
        if (existing is not null)
        {
            if (IsTakenByOther(codeOwners, pair, existing.Id) || claimedPairs.Contains(pair))
            {
                return Result.Failure<bool>(StoreErrors.CodeAlreadyExists);
            }

            Result configured = existing.Configure(
                item.Phone,
                item.Fax,
                item.Address,
                item.PostalCode,
                item.Latitude,
                item.Longitude,
                item.CityId,
                item.TagCode,
                item.NfcTagGuid,
                item.VisitQrCode,
                item.Description,
                existing.RoleCode,
                item.DiscountPercent,
                item.IsActive,
                now,
                customerId: item.CustomerId);

            if (configured.IsFailure)
            {
                return Result.Failure<bool>(configured.Error);
            }

            existing.UpdateIdentity(item.Name, code);
            storeRepository.SetOriginalRowVersion(existing, existing.RowVersion);
            claimedPairs.Add(pair);
            codeOwners[pair] = existing.Id;
            byId[existing.Id] = existing;
            byPair[pair] = existing;
            return true;
        }

        if (IsTakenByOther(codeOwners, pair, item.Id) || claimedPairs.Contains(pair))
        {
            return Result.Failure<bool>(StoreErrors.CodeAlreadyExists);
        }

        Result<Store> createResult = Store.Create(
            item.Id,
            item.CustomerId,
            item.Name,
            code,
            now,
            item.Phone,
            item.Address,
            item.PostalCode,
            item.TagCode,
            item.NfcTagGuid,
            item.VisitQrCode,
            item.CityId,
            item.Fax,
            item.Latitude,
            item.Longitude,
            item.Description,
            roleCode: null,
            discountPercent: item.DiscountPercent,
            isActive: item.IsActive);

        if (createResult.IsFailure)
        {
            return Result.Failure<bool>(createResult.Error);
        }

        Store store = createResult.Value;
        storeRepository.Add(store);
        claimedPairs.Add(pair);
        byId[store.Id] = store;
        byPair[pair] = store;
        codeOwners[pair] = store.Id;
        return true;
    }

    private static Store? FindExisting(
        ImportStoreItem item,
        Dictionary<Guid, Store> byId,
        Dictionary<(Guid CustomerId, string Code), Store> byPair)
    {
        if (byId.TryGetValue(item.Id, out Store? byStoreId))
        {
            return byStoreId;
        }

        string code = item.Code.Trim();
        return code.Length > 0 && byPair.TryGetValue((item.CustomerId, code), out Store? byStoreCode)
            ? byStoreCode
            : null;
    }

    private static bool IsTakenByOther(
        Dictionary<(Guid CustomerId, string Code), Guid> owners,
        (Guid CustomerId, string Code) key,
        Guid selfId) =>
        owners.TryGetValue(key, out Guid ownerId) && ownerId != selfId;
}
