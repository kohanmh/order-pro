using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.StoreVendorBranches;

[EtlRegistrationOrder(90)]
internal sealed class StoreVendorBranchesEtlTableReader(IDapperQueryExecutor<DataImportSourceQueryModule> executor) : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "StoreVendorBranches";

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
                [StoreId],
                [VendorId],
                [VendorBranchId],
                [DMLTypeID]
            FROM [dbo].[StoreVendorBranches]
            WHERE [PublicationBatchesGUID] = @PublicationBatchGuid
              AND (@AfterId IS NULL OR [Id] > @AfterId)
            ORDER BY [Id]
            """;

        IReadOnlyList<EtlStoreVendorBranch> rows = await executor.QueryAsync<EtlStoreVendorBranch>(QueryConsistency.Eventual, "dataimport.source.storevendorbranches.page", sql,
            new
            {
                BatchSize = batchSize,
                PublicationBatchGuid = publicationBatchGuid,
                AfterId = afterId
            }, cancellationToken);

        return rows
            .Select(row => new EtlExtractedRow(
                row.Id.ToString(),
                publicationBatchGuid.ToString(),
                JsonSerializer.Serialize(row, JsonOptions)))
            .ToArray();
    }
}
