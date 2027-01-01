using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Customers;

[EtlRegistrationOrder(80)]
internal sealed class CustomersEtlTableReader(IDapperQueryExecutor<DataImportSourceQueryModule> executor) : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Customers";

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
                [Code],
                [Name],
                [FirstName],
                [LastName],
                [NationalCode],
                [EconomicCode],
                [RegistrationNumber],
                [Phone],
                [Address],
                [PostalCode],
                [CreditLimit],
                [CurrentCredit],
                [IsActive],
                [RowVersion],
                [CreatedAt],
                [UpdatedAt],
                [DeletedAt],
                [IsDeleted],
                [DeletedByUserId],
                [DeleteReason],
                [OutSourceID],
                [OutSourceStatusID],
                [OutSourceCompanyID],
                [DMLTypeID]
            FROM [dbo].[Customers]
            WHERE [PublicationBatchesGUID] = @PublicationBatchGuid
              AND (@AfterId IS NULL OR [Id] > @AfterId)
            ORDER BY [Id]
            """;

        IReadOnlyList<EtlCustomer> customers = await executor.QueryAsync<EtlCustomer>(QueryConsistency.Eventual, "dataimport.source.customers.page", sql,
            new
            {
                BatchSize = batchSize,
                PublicationBatchGuid = publicationBatchGuid,
                AfterId = afterId
            }, cancellationToken);

        return customers
            .Select(customer => new EtlExtractedRow(
                customer.Id.ToString(),
                customer.RowVersion is { Length: > 0 }
                    ? Convert.ToBase64String(customer.RowVersion)
                    : publicationBatchGuid.ToString(),
                JsonSerializer.Serialize(customer, JsonOptions)))
            .ToArray();
    }
}
