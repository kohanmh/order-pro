using System.Data;
using Dapper;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

internal static class EtlPublicationBatchReader
{
    private const int CompletedStatus = 2;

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
              AND Status = @CompletedStatus
            ORDER BY [StartDate], [ID]
            """;

        IEnumerable<EtlPublicationBatch> batches = await connection.QueryAsync<EtlPublicationBatch>(
            new CommandDefinition(
                sql,
                new { TableName = tableName, CompletedStatus },
                cancellationToken: cancellationToken));

        return [.. batches];
    }
}
