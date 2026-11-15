using System.Data;
using Dapper;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

internal static class EtlPublicationBatchReader
{
    // OrderPro_ETL: Status = 0 means PublicationBatch is ready for Extract.
    private const int ReadyForExtractStatus = 0;

    public static async Task<IReadOnlyList<EtlPublicationBatch>> GetCompletedAsync(
        IDbConnection connection,
        string tableName,
        CancellationToken cancellationToken)
    {
        const string sql =
        """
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

        IEnumerable<EtlPublicationBatch> batches = await connection.QueryAsync<EtlPublicationBatch>(
            new CommandDefinition(
                sql,
                new { TableName = tableName, ReadyForExtractStatus },
                cancellationToken: cancellationToken));

        return [.. batches];
    }
}
