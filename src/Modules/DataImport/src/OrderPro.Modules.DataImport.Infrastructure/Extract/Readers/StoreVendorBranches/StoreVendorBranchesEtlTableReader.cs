using System.Data;
using System.Text.Json;
using Dapper;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.StoreVendorBranches;

internal sealed class StoreVendorBranchesEtlTableReader : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "StoreVendorBranches";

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
                [StoreId],
                [VendorId],
                [VendorBranchId],
                [DMLTypeID]
            FROM [dbo].[StoreVendorBranches]
            WHERE [PublicationBatchesGUID] = @PublicationBatchGuid
              AND (@AfterId IS NULL OR [Id] > @AfterId)
            ORDER BY [Id]
            """;

        IReadOnlyList<EtlStoreVendorBranch> rows =
        [
            .. await connection.QueryAsync<EtlStoreVendorBranch>(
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

        return rows
            .Select(row => new EtlExtractedRow(
                row.Id.ToString(),
                publicationBatchGuid.ToString(),
                JsonSerializer.Serialize(row, JsonOptions)))
            .ToArray();
    }
}
