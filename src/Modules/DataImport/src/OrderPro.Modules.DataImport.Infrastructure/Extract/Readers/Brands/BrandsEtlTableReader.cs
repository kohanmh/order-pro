using System.Data;
using System.Text.Json;
using Dapper;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Brands;

internal sealed class BrandsEtlTableReader : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Brands";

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
                [Name],
                [SearchName],
                [Slug],
                [LatinName],
                [ImagePath],
                [Priority],
                [IsActive],
                [IsFavourite],
                [CreatedAtUtc],
                [RowVersion],
                [OutSourceID],
                [DMLTypeID]
            FROM [dbo].[Brands]
            WHERE [PublicationBatchesGUID] = @PublicationBatchGuid
            AND (@AfterId IS NULL OR [Id] > @AfterId) ORDER BY [Id]
            """;

        IReadOnlyList<EtlBrand> brands =
        [
            .. await connection.QueryAsync<EtlBrand>(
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

        return brands
            .Select(brand => new EtlExtractedRow(
                brand.Id.ToString(),
                brand.RowVersion is { Length: > 0 }
                    ? Convert.ToBase64String(brand.RowVersion)
                    : publicationBatchGuid.ToString(),
                JsonSerializer.Serialize(brand, JsonOptions)))
            .ToArray();
    }
}
