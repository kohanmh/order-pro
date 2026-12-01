namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;

internal sealed class GetVendorDirectoryQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVendorDirectoryQuery, IReadOnlyList<VendorDirectoryItem>>
{
    public async Task<Result<IReadOnlyList<VendorDirectoryItem>>> Handle(
        GetVendorDirectoryQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT Id, Code, Name, IsActive
            FROM [pricing].[Vendors]
            ORDER BY Name, Id;
            """;

        return (await connection.QueryAsync<VendorDirectoryItem>(
            new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
    }
}
