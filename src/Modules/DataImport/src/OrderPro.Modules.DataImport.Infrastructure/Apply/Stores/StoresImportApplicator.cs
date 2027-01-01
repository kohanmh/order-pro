using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Infrastructure.Apply.Stores;

[EtlRegistrationOrder(60)]
internal sealed partial class StoresImportApplicator(
    ICustomersImportApi customerApi,
    ILogger<StoresImportApplicator> logger) : IImportEntityApplicator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Stores";

    // After Customers (Order 20): Store.CustomerId must already exist in [customers].
    public int Order => 30;

    public async Task<IReadOnlyDictionary<long, ApplyOutcome>> ApplyManyAsync(
        IReadOnlyList<ImportRecord> records,
        CancellationToken cancellationToken)
    {
        var outcomes = new Dictionary<long, ApplyOutcome>(records.Count);
        if (records.Count == 0)
        {
            return outcomes;
        }

        var prepared = new List<(long RecordId, ImportCustomersStoreItem Item)>(records.Count);

        foreach (ImportRecord record in records)
        {
            StagedStore? store = JsonSerializer.Deserialize<StagedStore>(record.Payload, JsonOptions);
            if (store is null || store.Id == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Invalid store payload");
                continue;
            }

            if (!Guid.TryParse(record.ExternalId, out Guid externalId) || externalId != store.Id)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("ExternalId does not match store payload id");
                continue;
            }

            if (store.DMLTypeID is not (StoreImportActions.Upsert
                or StoreImportActions.Update
                or StoreImportActions.Archive))
            {
                outcomes[record.Id] = ApplyOutcome.Fail($"Unsupported DMLTypeID {store.DMLTypeID}");
                continue;
            }

            bool isUpsert = store.DMLTypeID is StoreImportActions.Upsert or StoreImportActions.Update;

            if (isUpsert && store.CustomerId == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Store customer id is required");
                continue;
            }

            if (isUpsert && string.IsNullOrWhiteSpace(store.Name))
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Store name is required");
                continue;
            }

            if (isUpsert && string.IsNullOrWhiteSpace(store.Code))
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Store code is required");
                continue;
            }

            if (isUpsert && store.DiscountPercent is < 0 or > 100)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Discount percent must be between 0 and 100");
                continue;
            }

            if (isUpsert && store.Latitude is < -90 or > 90)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Latitude must be between -90 and 90");
                continue;
            }

            if (isUpsert && store.Longitude is < -180 or > 180)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Longitude must be between -180 and 180");
                continue;
            }

            string idempotencyKey = $"di:{record.BatchId:N}:{store.Id:N}:{store.DMLTypeID}";

            prepared.Add((record.Id, new ImportCustomersStoreItem(
                Id: store.Id,
                Action: store.DMLTypeID,
                IdempotencyKey: idempotencyKey,
                CustomerId: store.CustomerId,
                Name: store.Name?.Trim() ?? string.Empty,
                Code: store.Code?.Trim() ?? string.Empty,
                Phone: store.Phone ?? string.Empty,
                Fax: store.Fax,
                Address: store.Address ?? string.Empty,
                PostalCode: store.PostalCode ?? string.Empty,
                Latitude: store.Latitude,
                Longitude: store.Longitude,
                CityId: store.CityId,
                TagCode: store.TagCode ?? string.Empty,
                NfcTagGuid: store.NfcTagGuid,
                VisitQrCode: store.VisitQrCode,
                Description: store.Description,
                DiscountPercent: store.DiscountPercent,
                IsActive: store.IsActive)));
        }

        if (prepared.Count == 0)
        {
            return outcomes;
        }

        ImportStoresResponse response = await customerApi.ImportStoresAsync(
            new ImportStoresRequest([.. prepared.Select(x => x.Item)]),
            cancellationToken);

        if (response.Results.Count != prepared.Count)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "Customer ImportStores returned {ResultCount} results for {ItemCount} items",
                    response.Results.Count,
                    prepared.Count);
            }

            foreach ((long recordId, _) in prepared)
            {
                outcomes.TryAdd(recordId, ApplyOutcome.Fail("Store import result count mismatch"));
            }

            return outcomes;
        }

        for (int i = 0; i < prepared.Count; i++)
        {
            ImportCustomersStoreItemResult itemResult = response.Results[i];
            (long recordId, _) = prepared[i];
            outcomes[recordId] = itemResult.Succeeded
                ? ApplyOutcome.Ok()
                : ApplyOutcome.Fail(itemResult.ErrorCode ?? "Store import failed");

            if (!itemResult.Succeeded && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    "Store import failed for ImportRecord {RecordId} store {StoreId}: {ErrorCode}",
                    recordId,
                    itemResult.Id,
                    itemResult.ErrorCode);
            }
        }

        foreach (ImportRecord record in records)
        {
            outcomes.TryAdd(record.Id, ApplyOutcome.Fail("Apply skipped"));
        }

        return outcomes;
    }
}
