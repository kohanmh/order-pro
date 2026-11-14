using System.Data;
using System.Text.Json;
using Dapper;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Customers;

internal sealed class CustomersEtlTableReader : IEtlTableReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Customers";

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

        IReadOnlyList<EtlCustomer> customers =
        [
            .. await connection.QueryAsync<EtlCustomer>(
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
