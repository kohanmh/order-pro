using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Infrastructure.Apply.Products;

[EtlRegistrationOrder(30)]
internal sealed partial class ProductsImportApplicator(
    ICatalogImportApi catalogApi,
    ILogger<ProductsImportApplicator> logger) : IImportEntityApplicator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Products";

    public int Order => 10;

    public async Task<IReadOnlyDictionary<long, ApplyOutcome>> ApplyManyAsync(
        IReadOnlyList<ImportRecord> records,
        CancellationToken cancellationToken)
    {
        var outcomes = new Dictionary<long, ApplyOutcome>(records.Count);
        if (records.Count == 0)
        {
            return outcomes;
        }

        var prepared = new List<(long RecordId, ImportCatalogProductItem Item)>(records.Count);

        foreach (ImportRecord record in records)
        {
            StagedProduct? product = JsonSerializer.Deserialize<StagedProduct>(record.Payload, JsonOptions);
            if (product is null || product.Id == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Invalid product payload");
                continue;
            }

            if (!Guid.TryParse(record.ExternalId, out Guid externalId) || externalId != product.Id)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("ExternalId does not match product payload id");
                continue;
            }

            if (product.DMLTypeID is not (CatalogProductImportActions.Upsert or CatalogProductImportActions.Update or CatalogProductImportActions.Archive))
            {
                outcomes[record.Id] = ApplyOutcome.Fail($"Unsupported DMLTypeID {product.DMLTypeID}");
                continue;
            }

            // Keep under Catalog MutationReceipt Key max length (160).
            string idempotencyKey = $"di:{record.BatchId:N}:{product.Id:N}:{product.DMLTypeID}";

            prepared.Add((record.Id, new ImportCatalogProductItem(
                Id: product.Id,
                Action: product.DMLTypeID,
                IdempotencyKey: idempotencyKey,
                Name: product.Name ?? string.Empty,
                Slug: product.Slug ?? string.Empty,
                Sku: product.Sku ?? string.Empty,
                Unit: product.Unit ?? string.Empty,
                MinOrderQuantity: product.MinOrderQuantity,
                MaxOrderQuantity: product.MaxOrderQuantity,
                PackSize: product.PackSize,
                PiecesPerCarton: product.PiecesPerCarton,
                Price: product.BasePrice,
                Barcode: product.Barcode,
                Description: product.Description,
                IsActive: product.IsActive,
                IsFeatured: product.IsFeatured,
                SortOrder: product.SortOrder,
                OutsourceId: product.OutsourceId,
                VendorId: product.VendorID)));
        }

        if (prepared.Count == 0)
        {
            return outcomes;
        }

        ImportCatalogProductsResponse response = await catalogApi.ImportProductsAsync(new ImportCatalogProductsRequest([.. prepared.Select(x => x.Item)]),cancellationToken);

        if (response.Results.Count != prepared.Count)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError("Catalog ImportProducts returned {ResultCount} results for {ItemCount} items",response.Results.Count,prepared.Count);
            }

            foreach ((long recordId, _) in prepared)
            {
                outcomes.TryAdd(recordId, ApplyOutcome.Fail("Catalog import result count mismatch"));
            }

            return outcomes;
        }

        for (int i = 0; i < prepared.Count; i++)
        {
            ImportCatalogProductItemResult itemResult = response.Results[i];
            (long recordId, _) = prepared[i];
            outcomes[recordId] = itemResult.Succeeded? ApplyOutcome.Ok(): ApplyOutcome.Fail(itemResult.ErrorCode ?? "Catalog import failed");

            if (!itemResult.Succeeded && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("Catalog import failed for ImportRecord {RecordId} product {ProductId}: {ErrorCode}",recordId,itemResult.Id,itemResult.ErrorCode);
            }
        }

        foreach (ImportRecord record in records)
        {
            outcomes.TryAdd(record.Id, ApplyOutcome.Fail("Apply skipped"));
        }

        return outcomes;
    }
}
