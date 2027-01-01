using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Infrastructure.Apply.ProductCategories;

[EtlRegistrationOrder(40)]
internal sealed partial class ProductCategoriesImportApplicator(
    ICatalogImportApi catalogApi,
    ILogger<ProductCategoriesImportApplicator> logger) : IImportEntityApplicator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "ProductCategories";

    // After Products and Categories so both sides of the membership exist.
    public int Order => 15;

    public async Task<IReadOnlyDictionary<long, ApplyOutcome>> ApplyManyAsync(
        IReadOnlyList<ImportRecord> records,
        CancellationToken cancellationToken)
    {
        var outcomes = new Dictionary<long, ApplyOutcome>(records.Count);
        if (records.Count == 0)
        {
            return outcomes;
        }

        var prepared = new List<(long RecordId, ImportCatalogProductCategoryItem Item)>(records.Count);

        foreach (ImportRecord record in records)
        {
            StagedProductCategory? membership = JsonSerializer.Deserialize<StagedProductCategory>(
                record.Payload,
                JsonOptions);

            if (membership is null || membership.Id == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Invalid product-category payload");
                continue;
            }

            if (!Guid.TryParse(record.ExternalId, out Guid externalId) || externalId != membership.Id)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("ExternalId does not match product-category payload id");
                continue;
            }

            if (membership.DMLTypeID is not (CatalogProductCategoryImportActions.Upsert
                or CatalogProductCategoryImportActions.Update
                or CatalogProductCategoryImportActions.Archive))
            {
                outcomes[record.Id] = ApplyOutcome.Fail($"Unsupported DMLTypeID {membership.DMLTypeID}");
                continue;
            }

            bool isUpsert = membership.DMLTypeID is CatalogProductCategoryImportActions.Upsert
                or CatalogProductCategoryImportActions.Update;

            if (isUpsert && membership.ProductId == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("ProductId is required");
                continue;
            }

            if (isUpsert && membership.CategoryId == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("CategoryId is required");
                continue;
            }

            string idempotencyKey = $"di:{record.BatchId:N}:{membership.Id:N}:{membership.DMLTypeID}";

            prepared.Add((record.Id, new ImportCatalogProductCategoryItem(
                Id: membership.Id,
                Action: membership.DMLTypeID,
                IdempotencyKey: idempotencyKey,
                ProductId: membership.ProductId,
                CategoryId: membership.CategoryId)));
        }

        if (prepared.Count == 0)
        {
            return outcomes;
        }

        ImportCatalogProductCategoriesResponse response = await catalogApi.ImportProductCategoriesAsync(
            new ImportCatalogProductCategoriesRequest([.. prepared.Select(x => x.Item)]),
            cancellationToken);

        if (response.Results.Count != prepared.Count)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "Catalog ImportProductCategories returned {ResultCount} results for {ItemCount} items",
                    response.Results.Count,
                    prepared.Count);
            }

            foreach ((long recordId, _) in prepared)
            {
                outcomes.TryAdd(recordId, ApplyOutcome.Fail("Product-category import result count mismatch"));
            }

            return outcomes;
        }

        for (int i = 0; i < prepared.Count; i++)
        {
            ImportCatalogProductCategoryItemResult itemResult = response.Results[i];
            (long recordId, _) = prepared[i];
            outcomes[recordId] = itemResult.Succeeded
                ? ApplyOutcome.Ok()
                : ApplyOutcome.Fail(itemResult.ErrorCode ?? "Product-category import failed");

            if (!itemResult.Succeeded && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    "Product-category import failed for ImportRecord {RecordId} membership {MembershipId}: {ErrorCode}",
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
