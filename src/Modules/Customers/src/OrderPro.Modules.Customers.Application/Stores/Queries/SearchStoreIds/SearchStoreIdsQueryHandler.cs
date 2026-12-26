using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStoreIds;

internal sealed class SearchStoreIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchStoreIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        SearchStoreIdsQuery request,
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
            SELECT TOP (200) s.[Id]
            FROM [customers].Stores AS s
            WHERE
                LOWER(s.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(s.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(ISNULL(s.[Phone], N'')) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(36), s.[Id]) LIKE N'%' + @Search + N'%'
            ORDER BY s.[Name] ASC, s.[Id] ASC;
            """;

        List<Guid> ids = (await connection.QueryAsync<Guid>(
            new CommandDefinition(sql, new { Search = term }, cancellationToken: cancellationToken))).AsList();
        return ids;
    }
}
