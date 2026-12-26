using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomerIds;

internal sealed class SearchCustomerIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchCustomerIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        SearchCustomerIdsQuery request,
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
            SELECT TOP (200) c.[Id]
            FROM [customers].Customers AS c
            WHERE
                LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(c.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
            ORDER BY c.[Name] ASC, c.[Id] ASC;
            """;

        List<Guid> ids = (await connection.QueryAsync<Guid>(
            new CommandDefinition(sql, new { Search = term }, cancellationToken: cancellationToken))).AsList();
        return ids;
    }
}
