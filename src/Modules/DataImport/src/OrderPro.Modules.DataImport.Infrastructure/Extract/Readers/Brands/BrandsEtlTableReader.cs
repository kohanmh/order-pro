using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Brands;

[EtlRegistrationOrder(30)]
internal sealed class BrandsEtlTableReader(IDapperQueryExecutor<DataImportSourceQueryModule> executor) : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Brands";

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

        IReadOnlyList<EtlBrand> brands = await executor.QueryAsync<EtlBrand>(QueryConsistency.Eventual, "dataimport.source.brands.page", sql,
            new
            {
                BatchSize = batchSize,
                PublicationBatchGuid = publicationBatchGuid,
                AfterId = afterId
            }, cancellationToken);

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
