using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.ProductCategories;

[EtlRegistrationOrder(40)]
internal sealed class ProductCategoriesEtlTableReader(IDapperQueryExecutor<DataImportSourceQueryModule> executor) : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "ProductCategories";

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
                [ProductId],
                [CategoryId],
                [DMLTypeID]
            FROM [dbo].[ProductCategories]
            WHERE [PublicationBatchesGUID] = @PublicationBatchGuid
            AND (@AfterId IS NULL OR [Id] > @AfterId) ORDER BY [Id]
            """;

        IReadOnlyList<EtlProductCategory> rows = await executor.QueryAsync<EtlProductCategory>(QueryConsistency.Eventual, "dataimport.source.productcategories.page", sql,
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
