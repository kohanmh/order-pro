using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Infrastructure.Apply.Brands;

[EtlRegistrationOrder(10)]
internal sealed partial class BrandsImportApplicator(
    ICatalogImportApi catalogApi,
    ILogger<BrandsImportApplicator> logger) : IImportEntityApplicator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Brands";

    // Before Products so brand references can resolve later if needed.
    public int Order => 5;

    public async Task<IReadOnlyDictionary<long, ApplyOutcome>> ApplyManyAsync(
        IReadOnlyList<ImportRecord> records,
        CancellationToken cancellationToken)
    {
        var outcomes = new Dictionary<long, ApplyOutcome>(records.Count);
        if (records.Count == 0)
        {
            return outcomes;
        }

        var prepared = new List<(long RecordId, ImportCatalogBrandItem Item)>(records.Count);

        foreach (ImportRecord record in records)
        {
            StagedBrand? brand = JsonSerializer.Deserialize<StagedBrand>(record.Payload, JsonOptions);
            if (brand is null || brand.Id == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Invalid brand payload");
                continue;
            }

            if (!Guid.TryParse(record.ExternalId, out Guid externalId) || externalId != brand.Id)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("ExternalId does not match brand payload id");
                continue;
            }

            if (brand.DMLTypeID is not (CatalogBrandImportActions.Upsert
                or CatalogBrandImportActions.Update
                or CatalogBrandImportActions.Archive))
            {
                outcomes[record.Id] = ApplyOutcome.Fail($"Unsupported DMLTypeID {brand.DMLTypeID}");
                continue;
            }

            bool isUpsert = brand.DMLTypeID is CatalogBrandImportActions.Upsert or CatalogBrandImportActions.Update;

            if (isUpsert && string.IsNullOrWhiteSpace(brand.Name))
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Brand name is required");
                continue;
            }

            if (isUpsert && string.IsNullOrWhiteSpace(brand.Slug))
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Brand slug is required");
                continue;
            }

            string idempotencyKey = $"di:{record.BatchId:N}:{brand.Id:N}:{brand.DMLTypeID}";

            prepared.Add((record.Id, new ImportCatalogBrandItem(
                Id: brand.Id,
                Action: brand.DMLTypeID,
                IdempotencyKey: idempotencyKey,
                Name: brand.Name?.Trim() ?? string.Empty,
                Slug: brand.Slug?.Trim() ?? string.Empty,
                LatinName: brand.LatinName,
                ImagePath: brand.ImagePath,
                Priority: brand.Priority,
                IsActive: brand.IsActive,
                IsFavourite: brand.IsFavourite,
                OutSourceId: brand.OutSourceID)));
        }

        if (prepared.Count == 0)
        {
            return outcomes;
        }

        ImportCatalogBrandsResponse response = await catalogApi.ImportBrandsAsync(
            new ImportCatalogBrandsRequest([.. prepared.Select(x => x.Item)]),
            cancellationToken);

        if (response.Results.Count != prepared.Count)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "Catalog ImportBrands returned {ResultCount} results for {ItemCount} items",
                    response.Results.Count,
                    prepared.Count);
            }

            foreach ((long recordId, _) in prepared)
            {
                outcomes.TryAdd(recordId, ApplyOutcome.Fail("Brand import result count mismatch"));
            }

            return outcomes;
        }

        for (int i = 0; i < prepared.Count; i++)
        {
            ImportCatalogBrandItemResult itemResult = response.Results[i];
            (long recordId, _) = prepared[i];
            outcomes[recordId] = itemResult.Succeeded
                ? ApplyOutcome.Ok()
                : ApplyOutcome.Fail(itemResult.ErrorCode ?? "Brand import failed");

            if (!itemResult.Succeeded && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    "Brand import failed for ImportRecord {RecordId} brand {BrandId}: {ErrorCode}",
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
