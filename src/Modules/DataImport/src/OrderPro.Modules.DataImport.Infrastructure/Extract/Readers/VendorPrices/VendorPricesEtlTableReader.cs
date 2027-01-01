using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.VendorPrices;

[EtlRegistrationOrder(60)]
internal sealed class VendorPricesEtlTableReader(IDapperQueryExecutor<DataImportSourceQueryModule> executor) : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "VendorPrices";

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

        IReadOnlyList<EtlVendorPrice> vendorPrices = await executor.QueryAsync<EtlVendorPrice>(QueryConsistency.Eventual, "dataimport.source.vendorprices.page", sql,
            new
            {
                BatchSize = batchSize,
                PublicationBatchGuid = publicationBatchGuid,
                AfterId = afterId
            }, cancellationToken);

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
