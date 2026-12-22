using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Users.Queries.SearchUserIds;

internal sealed class SearchUserIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchUserIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        SearchUserIdsQuery request,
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
            SELECT TOP (200) u.[Id]
            FROM [identity].Users AS u
            WHERE
                LOWER(u.[FirstName]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(u.[LastName]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(CONCAT(u.[FirstName], N' ', u.[LastName])) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(u.[Mobile]) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(36), u.[Id]) LIKE N'%' + @Search + N'%'
            ORDER BY u.[LastName] ASC, u.[FirstName] ASC, u.[Id] ASC;
            """;

        List<Guid> ids = (await connection.QueryAsync<Guid>(
            new CommandDefinition(sql, new { Search = term }, cancellationToken: cancellationToken))).AsList();
        return ids;
    }
}
