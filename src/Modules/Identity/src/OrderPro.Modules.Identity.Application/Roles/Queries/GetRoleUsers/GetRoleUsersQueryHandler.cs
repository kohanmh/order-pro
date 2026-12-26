using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUsers;

internal sealed class GetRoleUserQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRoleUserQuery, PaginatedResult<RoleUserResponse>>
{
    public async Task<Result<PaginatedResult<RoleUserResponse>>> Handle(
        GetRoleUserQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string fromAndWhere =
            """
            FROM [identity].[UserRoles] AS ur
            INNER JOIN [identity].[Users] AS u ON u.Id = ur.UserId
            WHERE ur.[RoleId] = @RoleId
              AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR LOWER(u.FirstName) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(u.LastName) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))))
                        LIKE '%' + LOWER(@Search) + '%'
                    OR CONVERT(nvarchar(36), u.Id) LIKE '%' + @Search + '%'
                    OR (
                        CASE u.[Status]
                            WHEN 0 THEN N'در انتظار تایید'
                            WHEN 1 THEN N'فعال'
                            WHEN 2 THEN N'غیر فعال'
                            ELSE N'Unknown'
                        END
                    ) LIKE N'%' + @Search + N'%'
                  )
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                $"SELECT COUNT(*) {fromAndWhere};",
                new { RoleId = request.Id, Search = term },
                cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                u.[Id] AS {nameof(RoleUserResponse.Id)},
                u.[FirstName] AS {nameof(RoleUserResponse.FirstName)},
                u.[LastName] AS {nameof(RoleUserResponse.LastName)},
                CASE u.[Status]
                    WHEN 0 THEN N'در انتظار تایید'
                    WHEN 1 THEN N'فعال'
                    WHEN 2 THEN N'غیر فعال'
                    ELSE N'Unknown'
                END AS [{nameof(RoleUserResponse.Status)}]
            {fromAndWhere}
            ORDER BY u.[LastName] ASC, u.[FirstName] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            RoleId = request.Id,
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<RoleUserResponse> items = (await connection.QueryAsync<RoleUserResponse>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<RoleUserResponse>(items, page, pageSize, totalCount);
    }
}
