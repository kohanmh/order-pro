namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;

internal sealed class GetVendorDirectoryQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVendorDirectoryQuery, IReadOnlyList<VendorDirectoryResponse>>
{
    public async Task<Result<IReadOnlyList<VendorDirectoryResponse>>> Handle(
        GetVendorDirectoryQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
            SELECT
                [Id]       AS {nameof(VendorDirectoryResponse.Id)},
                [Code]     AS {nameof(VendorDirectoryResponse.Code)},
                [Name]     AS {nameof(VendorDirectoryResponse.Name)},
                [IsActive] AS {nameof(VendorDirectoryResponse.IsActive)}
            FROM [pricing].[Vendors]
            ORDER BY [Name] ASC, [Id] ASC;
            """;

        return (await connection.QueryAsync<VendorDirectoryResponse>(
            new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
    }
}
