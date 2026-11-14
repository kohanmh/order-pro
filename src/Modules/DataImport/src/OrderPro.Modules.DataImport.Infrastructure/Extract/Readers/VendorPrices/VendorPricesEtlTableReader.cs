using System.Data;
using System.Text.Json;
using Dapper;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.VendorPrices;

internal sealed class VendorPricesEtlTableReader : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "VendorPrices";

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
                [VendorProductId],
                [CustomerId],
                [StoreId],
                [MinimumQuantity],
                [Price],
                [UnitCost],
                [ValidFromUtc],
                [ValidUntilUtc],
                [IsActive],
                [CreatedAtUtc],
                [RowVersion],
                [CreatedByUserId],
                [DMLTypeID]
            FROM [dbo].[VendorPrices]
            WHERE [PublicationBatchesGUID] = @PublicationBatchGuid
              AND (@AfterId IS NULL OR [Id] > @AfterId)
            ORDER BY [Id]
            """;

        IReadOnlyList<EtlVendorPrice> vendorPrices =
        [
            .. await connection.QueryAsync<EtlVendorPrice>(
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

        return vendorPrices
            .Select(item => new EtlExtractedRow(
                item.Id.ToString(),
                item.RowVersion is { Length: > 0 }
                    ? Convert.ToBase64String(item.RowVersion)
                    : publicationBatchGuid.ToString(),
                JsonSerializer.Serialize(item, JsonOptions)))
            .ToArray();
    }
}
