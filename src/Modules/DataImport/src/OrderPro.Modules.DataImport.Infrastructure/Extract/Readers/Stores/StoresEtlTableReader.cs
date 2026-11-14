using System.Data;
using System.Text.Json;
using Dapper;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Stores;

internal sealed class StoresEtlTableReader : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Stores";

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
                [CustomerId],
                [Name],
                [Code],
                [Phone],
                [Fax],
                [Address],
                [PostalCode],
                [Latitude],
                [Longitude],
                [CityId],
                [TagCode],
                [NfcTagGuid],
                [VisitQrCode],
                [Description],
                [DiscountPercent],
                [IsActive],
                [CreatedAt],
                [UpdatedAt],
                [RowVersion],
                [DMLTypeID]
            FROM [dbo].[Stores]
            WHERE [PublicationBatchesGUID] = @PublicationBatchGuid
              AND (@AfterId IS NULL OR [Id] > @AfterId)
            ORDER BY [Id]
            """;

        IReadOnlyList<EtlStore> stores =
        [
            .. await connection.QueryAsync<EtlStore>(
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

        return stores
            .Select(store => new EtlExtractedRow(
                store.Id.ToString(),
                store.RowVersion is { Length: > 0 }
                    ? Convert.ToBase64String(store.RowVersion)
                    : publicationBatchGuid.ToString(),
                JsonSerializer.Serialize(store, JsonOptions)))
            .ToArray();
    }
}
