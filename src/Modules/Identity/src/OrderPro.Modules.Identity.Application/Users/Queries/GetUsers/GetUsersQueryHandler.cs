using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUsers;

internal sealed class GetUsersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetUsersQuery, PaginatedResult<UserItemResponse>>
{
    public async Task<Result<PaginatedResult<UserItemResponse>>> Handle(
        GetUsersQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [identity].Users AS u
            WHERE
                @Search IS NULL 
                OR @Search = '' 
                OR LOWER(u.Username) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(u.Mobile) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(u.FirstName) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(u.LastName) LIKE '%' + LOWER(@Search) + '%'

            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, new { Search = term }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
            u.[Id],
            u.[FirstName],
            u.[LastName],
            u.[Email],
            u.[Mobile],
            CASE u.[Status]
                WHEN 0 THEN N'در انتظار تایید'
                WHEN 1 THEN N'فعال'
                WHEN 2 THEN N'غیر فعال'
                ELSE N'Unknown'
            END AS [Status],
            u.[CreatedAt]
            {baseSql}
            ORDER BY u.LastName ASC, u.FirstName ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize };

        List<UserItemResponse> items = (await connection.QueryAsync<UserItemResponse>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<UserItemResponse>(items, page, pageSize, totalCount);
    }
}
