using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Infrastructure.Apply.Categories;

[EtlRegistrationOrder(20)]
internal sealed partial class CategoriesImportApplicator(
    ICatalogImportApi catalogApi,
    ILogger<CategoriesImportApplicator> logger) : IImportEntityApplicator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Categories";

    // After Brands, before Products so parent/product category links can resolve.
    public int Order => 6;

    public async Task<IReadOnlyDictionary<long, ApplyOutcome>> ApplyManyAsync(
        IReadOnlyList<ImportRecord> records,
        CancellationToken cancellationToken)
    {
        var outcomes = new Dictionary<long, ApplyOutcome>(records.Count);
        if (records.Count == 0)
        {
            return outcomes;
        }

        var prepared = new List<(long RecordId, ImportCatalogCategoryItem Item)>(records.Count);

        foreach (ImportRecord record in records)
        {
            StagedCategory? category = JsonSerializer.Deserialize<StagedCategory>(record.Payload, JsonOptions);
            if (category is null || category.Id == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Invalid category payload");
                continue;
            }

            if (!Guid.TryParse(record.ExternalId, out Guid externalId) || externalId != category.Id)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("ExternalId does not match category payload id");
                continue;
            }

            if (category.DMLTypeID is not (CatalogCategoryImportActions.Upsert
                or CatalogCategoryImportActions.Update
                or CatalogCategoryImportActions.Archive))
            {
                outcomes[record.Id] = ApplyOutcome.Fail($"Unsupported DMLTypeID {category.DMLTypeID}");
                continue;
            }

            bool isUpsert = category.DMLTypeID is CatalogCategoryImportActions.Upsert
                or CatalogCategoryImportActions.Update;

            if (isUpsert && string.IsNullOrWhiteSpace(category.Name))
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Category name is required");
                continue;
            }

            if (isUpsert && string.IsNullOrWhiteSpace(category.Slug))
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Category slug is required");
                continue;
            }

            string idempotencyKey = $"di:{record.BatchId:N}:{category.Id:N}:{category.DMLTypeID}";

            prepared.Add((record.Id, new ImportCatalogCategoryItem(
                Id: category.Id,
                Action: category.DMLTypeID,
                IdempotencyKey: idempotencyKey,
                Name: category.Name?.Trim() ?? string.Empty,
                Slug: category.Slug?.Trim() ?? string.Empty,
                ParentId: category.ParentId is Guid parent && parent != Guid.Empty ? parent : null,
                ImagePath: category.ImagePath,
                SortOrder: category.SortOrder,
                // Tax rates are imported separately; Catalog import ignores TaxRateId.
                TaxRateId: null,
                IsActive: category.IsActive)));
        }

        if (prepared.Count == 0)
        {
            return outcomes;
        }

        ImportCatalogCategoriesResponse response = await catalogApi.ImportCategoriesAsync(
            new ImportCatalogCategoriesRequest([.. prepared.Select(x => x.Item)]),
            cancellationToken);

        if (response.Results.Count != prepared.Count)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "Catalog ImportCategories returned {ResultCount} results for {ItemCount} items",
                    response.Results.Count,
                    prepared.Count);
            }

            foreach ((long recordId, _) in prepared)
            {
                outcomes.TryAdd(recordId, ApplyOutcome.Fail("Category import result count mismatch"));
            }

            return outcomes;
        }

        for (int i = 0; i < prepared.Count; i++)
        {
            ImportCatalogCategoryItemResult itemResult = response.Results[i];
            (long recordId, _) = prepared[i];
            outcomes[recordId] = itemResult.Succeeded
                ? ApplyOutcome.Ok()
                : ApplyOutcome.Fail(itemResult.ErrorCode ?? "Category import failed");

            if (!itemResult.Succeeded && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    "Category import failed for ImportRecord {RecordId} category {CategoryId}: {ErrorCode}",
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
