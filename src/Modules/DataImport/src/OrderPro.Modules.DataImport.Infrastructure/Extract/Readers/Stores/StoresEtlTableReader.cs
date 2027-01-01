using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Stores;

[EtlRegistrationOrder(70)]
internal sealed class StoresEtlTableReader(IDapperQueryExecutor<DataImportSourceQueryModule> executor) : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Stores";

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

        IReadOnlyList<EtlStore> stores = await executor.QueryAsync<EtlStore>(QueryConsistency.Eventual, "dataimport.source.stores.page", sql,
            new
            {
                BatchSize = batchSize,
                PublicationBatchGuid = publicationBatchGuid,
                AfterId = afterId
            }, cancellationToken);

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
