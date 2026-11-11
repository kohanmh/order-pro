using System.Data;
using System.Text.Json;
using Dapper;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Products;

internal sealed class ProductsEtlTableReader : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Products";

    public async Task<IReadOnlyList<EtlExtractedRow>> ReadPageAsync(
        IDbConnection connection,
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

        IReadOnlyList<EtlProduct> products =
        [
            .. await connection.QueryAsync<EtlProduct>(
                new CommandDefinition(
                    sql,
                    new
                    {
                        BatchSize = batchSize,
                        PublicationBatchGuid = publicationBatchGuid,
                        AfterId = afterId
                    },
                    cancellationToken: cancellationToken))
        ];

        return products
            .Select(product => new EtlExtractedRow(
                product.Id.ToString(),
                product.RowVersion is { Length: > 0 }? Convert.ToBase64String(product.RowVersion): publicationBatchGuid.ToString(),
                JsonSerializer.Serialize(product, JsonOptions)))
            .ToArray();
    }
}
