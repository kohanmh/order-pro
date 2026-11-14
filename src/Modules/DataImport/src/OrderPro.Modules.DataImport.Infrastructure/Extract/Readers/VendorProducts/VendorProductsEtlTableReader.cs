using System.Data;
using System.Text.Json;
using Dapper;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.VendorProducts;

internal sealed class VendorProductsEtlTableReader : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "VendorProducts";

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
                [VendorBranchId],
                [ProductId],
                [VendorSku],
                [MinimumQuantity],
                [IsActive],
                [CreatedAtUtc],
                [UpdatedAtUtc],
                [RowVersion],
                [DMLTypeID]
            FROM [dbo].[VendorProducts]
            WHERE [PublicationBatchesGUID] = @PublicationBatchGuid
              AND (@AfterId IS NULL OR [Id] > @AfterId)
            ORDER BY [Id]
            """;

        IReadOnlyList<EtlVendorProduct> vendorProducts =
        [
            .. await connection.QueryAsync<EtlVendorProduct>(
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

        return vendorProducts
            .Select(item => new EtlExtractedRow(
                item.Id.ToString(),
                item.RowVersion is { Length: > 0 }
                    ? Convert.ToBase64String(item.RowVersion)
                    : publicationBatchGuid.ToString(),
                JsonSerializer.Serialize(item, JsonOptions)))
            .ToArray();
    }
}
