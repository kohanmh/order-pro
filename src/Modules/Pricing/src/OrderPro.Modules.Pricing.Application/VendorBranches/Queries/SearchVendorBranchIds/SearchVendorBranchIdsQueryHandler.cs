using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranchIds;

internal sealed class SearchVendorBranchIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchVendorBranchIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        SearchVendorBranchIdsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return Array.Empty<Guid>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (200) b.[Id]
            FROM [pricing].VendorBranches AS b
            LEFT JOIN [pricing].Vendors AS v ON v.[Id] = b.[VendorId]
            WHERE
                LOWER(b.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(b.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(36), b.[Id]) LIKE N'%' + @Search + N'%'
                OR LOWER(ISNULL(v.[Name], N'')) LIKE N'%' + LOWER(@Search) + N'%'
            ORDER BY b.[Name] ASC, b.[Id] ASC;
            """;

        List<Guid> ids = (await connection.QueryAsync<Guid>(
            new CommandDefinition(sql, new { Search = term }, cancellationToken: cancellationToken))).AsList();
        return ids;
    }
}
