using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

internal sealed class EtlPublicationBatchReader(IDapperQueryExecutor<DataImportSourceQueryModule> executor)
{
    // OrderPro_ETL: Status = 0 means PublicationBatch is ready for Extract.
    private const int ReadyForExtractStatus = 0;

    public Task<IReadOnlyList<EtlPublicationBatch>> GetCompletedAsync(string tableName, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                [ID] AS Id,
                [TableName],
                [GUID] AS Guid,
                [StartDate],
                [Status]
            FROM [dbo].[PublicationBatches]
            WHERE [TableName] = @TableName
              AND Status = @ReadyForExtractStatus
            ORDER BY [StartDate], [ID]
            """;

        return executor.QueryAsync<EtlPublicationBatch>(QueryConsistency.Eventual, "dataimport.source.publication-batches.ready",
            sql, new { TableName = tableName, ReadyForExtractStatus }, cancellationToken);
    }
}
