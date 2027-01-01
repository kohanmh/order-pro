using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Infrastructure.Apply.StoreVendorBranches;

[EtlRegistrationOrder(70)]
internal sealed partial class StoreVendorBranchesImportApplicator(
    ICustomersImportApi customerApi,
    ILogger<StoreVendorBranchesImportApplicator> logger) : IImportEntityApplicator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "StoreVendorBranches";

    // After Stores (Order 30): StoreId must already exist in [customers].
    public int Order => 40;

    public async Task<IReadOnlyDictionary<long, ApplyOutcome>> ApplyManyAsync(
        IReadOnlyList<ImportRecord> records,
        CancellationToken cancellationToken)
    {
        var outcomes = new Dictionary<long, ApplyOutcome>(records.Count);
        if (records.Count == 0)
        {
            return outcomes;
        }

        var prepared = new List<(long RecordId, ImportCustomersStoreVendorBranchItem Item)>(records.Count);

        foreach (ImportRecord record in records)
        {
            StagedStoreVendorBranch? mapping = JsonSerializer.Deserialize<StagedStoreVendorBranch>(
                record.Payload,
                JsonOptions);

            if (mapping is null || mapping.Id == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Invalid store-vendor-branch payload");
                continue;
            }

            if (!Guid.TryParse(record.ExternalId, out Guid externalId) || externalId != mapping.Id)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("ExternalId does not match store-vendor-branch payload id");
                continue;
            }

            if (mapping.DMLTypeID is not (StoreVendorBranchImportActions.Upsert
                or StoreVendorBranchImportActions.Update
                or StoreVendorBranchImportActions.Archive))
            {
                outcomes[record.Id] = ApplyOutcome.Fail($"Unsupported DMLTypeID {mapping.DMLTypeID}");
                continue;
            }

            if (mapping.StoreId == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("StoreId is required");
                continue;
            }

            if (mapping.VendorId == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("VendorId is required");
                continue;
            }

            if (mapping.VendorBranchId == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("VendorBranchId is required");
                continue;
            }

            string idempotencyKey = $"di:{record.BatchId:N}:{mapping.Id:N}:{mapping.DMLTypeID}";

            prepared.Add((record.Id, new ImportCustomersStoreVendorBranchItem(
                Id: mapping.Id,
                Action: mapping.DMLTypeID,
                IdempotencyKey: idempotencyKey,
                StoreId: mapping.StoreId,
                VendorId: mapping.VendorId,
                VendorBranchId: mapping.VendorBranchId)));
        }

        if (prepared.Count == 0)
        {
            return outcomes;
        }

        ImportStoreVendorBranchesResponse response = await customerApi.ImportStoreVendorBranchesAsync(
            new ImportStoreVendorBranchesRequest([.. prepared.Select(x => x.Item)]),
            cancellationToken);

        if (response.Results.Count != prepared.Count)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "Customer ImportStoreVendorBranches returned {ResultCount} results for {ItemCount} items",
                    response.Results.Count,
                    prepared.Count);
            }

            foreach ((long recordId, _) in prepared)
            {
                outcomes.TryAdd(recordId, ApplyOutcome.Fail("Store-vendor-branch import result count mismatch"));
            }

            return outcomes;
        }

        for (int i = 0; i < prepared.Count; i++)
        {
            ImportCustomersStoreVendorBranchItemResult itemResult = response.Results[i];
            (long recordId, _) = prepared[i];
            outcomes[recordId] = itemResult.Succeeded
                ? ApplyOutcome.Ok()
                : ApplyOutcome.Fail(itemResult.ErrorCode ?? "Store-vendor-branch import failed");

            if (!itemResult.Succeeded && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    "Store-vendor-branch import failed for ImportRecord {RecordId} mapping {MappingId}: {ErrorCode}",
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
