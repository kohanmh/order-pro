using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.VendorProducts;

[EtlRegistrationOrder(50)]
internal sealed class VendorProductsEtlTableReader(IDapperQueryExecutor<DataImportSourceQueryModule> executor) : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "VendorProducts";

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

        IReadOnlyList<EtlVendorProduct> vendorProducts = await executor.QueryAsync<EtlVendorProduct>(QueryConsistency.Eventual, "dataimport.source.vendorproducts.page", sql,
            new
            {
                BatchSize = batchSize,
                PublicationBatchGuid = publicationBatchGuid,
                AfterId = afterId
            }, cancellationToken);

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
