using System.Data;
using Dapper;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Products;

internal sealed class ProductsEtlTableReader : IEtlTableReader
{
    public string EntityType => "Products";

    public async Task<EtlTableExtractResult> ReadAsync(
        IDbConnection connection,
        int batchSize,
        CancellationToken cancellationToken)
    {
        const string sql =
        """
            SELECT TOP (@BatchSize)
                Id,
                PublicationBatchesGUID,
                Name,
                Slug,
                Sku,
                Barcode,
                BrandId,
                TaxRateId,
                Description,
                Unit,
                MinOrderQuantity,
                MaxOrderQuantity,
                PackSize,
                PiecesPerCarton,
                BasePrice,
                IsActive,
                IsFeatured,
                SortOrder,
                SearchName,
                OutsourceId,
                CreatedAtUtc,
                UpdatedAtUtc,
                RowVersion,
                VendorID,
                DMLTypeID
            FROM [dbo].[Products]
            ORDER BY UpdatedAtUtc, Id
        """;

        IReadOnlyList<EtlProduct> products =
        [
            .. await connection.QueryAsync<EtlProduct>(
                new CommandDefinition(
                    sql,
                    new { BatchSize = batchSize },
                    cancellationToken: cancellationToken))
        ];

        return new EtlTableExtractResult(EntityType, products.Count);
    }
}
