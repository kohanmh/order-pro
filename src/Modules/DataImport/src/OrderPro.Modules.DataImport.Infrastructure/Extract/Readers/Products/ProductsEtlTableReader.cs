using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Products;

[EtlRegistrationOrder(10)]
internal sealed class ProductsEtlTableReader(IDapperQueryExecutor<DataImportSourceQueryModule> executor) : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Products";

    public async Task<IReadOnlyList<EtlExtractedRow>> ReadPageAsync(
        Guid publicationBatchGuid,
        string? lastProcessedId,
        int batchSize,
        CancellationToken cancellationToken)
    {
        Guid? afterId = Guid.TryParse(lastProcessedId, out Guid parsed) ? parsed : null;

        const string sql =
        """
            SELECT TOP (@BatchSize)
                [Id],
                [PublicationBatchesGUID],
                [Name],
                [Slug],
                [Sku],
                [Barcode],
                [BrandId],
                [TaxRateId],
                [Description],
                [Unit],
                [MinOrderQuantity],
                [MaxOrderQuantity],
                [PackSize],
                [PiecesPerCarton],
                [BasePrice],
                [IsActive],
                [IsFeatured],
                [SortOrder],
                [SearchName],
                [OutsourceId],
                [CreatedAtUtc],
                [UpdatedAtUtc],
                [RowVersion],
                [VendorID],
                [DMLTypeID]
            FROM [dbo].[Products]
            WHERE [PublicationBatchesGUID] = @PublicationBatchGuid
              AND (@AfterId IS NULL OR [Id] > @AfterId)
            ORDER BY [Id]
            """;

        IReadOnlyList<EtlProduct> products = await executor.QueryAsync<EtlProduct>(QueryConsistency.Eventual, "dataimport.source.products.page", sql,
            new
            {
                BatchSize = batchSize,
                PublicationBatchGuid = publicationBatchGuid,
                AfterId = afterId
            }, cancellationToken);

        return products
            .Select(product => new EtlExtractedRow(
                product.Id.ToString(),
                product.RowVersion is { Length: > 0 }? Convert.ToBase64String(product.RowVersion): publicationBatchGuid.ToString(),
                JsonSerializer.Serialize(product, JsonOptions)))
            .ToArray();
    }
}
