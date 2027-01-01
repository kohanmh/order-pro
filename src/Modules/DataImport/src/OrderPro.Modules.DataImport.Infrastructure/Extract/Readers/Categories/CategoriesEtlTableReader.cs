using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Categories;

[EtlRegistrationOrder(20)]
internal sealed class CategoriesEtlTableReader(IDapperQueryExecutor<DataImportSourceQueryModule> executor) : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Categories";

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
                [ParentId],
                [ImagePath],
                [SortOrder],
                [TaxRateId],
                [IsActive],
                [CreatedAtUtc],
                [RowVersion],
                [DMLTypeID]
            FROM [dbo].[Categories]
            WHERE [PublicationBatchesGUID] = @PublicationBatchGuid
            AND (@AfterId IS NULL OR [Id] > @AfterId)ORDER BY [Id]
            """;

        IReadOnlyList<EtlCategory> categories = await executor.QueryAsync<EtlCategory>(QueryConsistency.Eventual, "dataimport.source.categories.page", sql,
            new
            {
                BatchSize = batchSize,
                PublicationBatchGuid = publicationBatchGuid,
                AfterId = afterId
            }, cancellationToken);

        return categories
            .Select(category => new EtlExtractedRow(
                category.Id.ToString(),
                category.RowVersion is { Length: > 0 }
                    ? Convert.ToBase64String(category.RowVersion)
                    : publicationBatchGuid.ToString(),
                JsonSerializer.Serialize(category, JsonOptions)))
            .ToArray();
    }
}
