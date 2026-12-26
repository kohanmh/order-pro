using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.All;

internal sealed class GetAllRolesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAllRolesQuery, List<AllRoleItemResponse>>
{
    public async Task<Result<List<AllRoleItemResponse>>> Handle(
    GetAllRolesQuery request,
    CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection =
            await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
                SELECT
                    Id AS  {nameof(AllRoleItemResponse.Id)},
                    Name AS  {nameof(AllRoleItemResponse.Name)}
                FROM [identity].Roles
                WHERE IsActive = 1
                  AND (
                        @Search IS NULL
                        OR CONVERT(nvarchar(16), Id) LIKE N'%' + @Search + N'%'
                        OR LOWER(Name) LIKE N'%' + LOWER(@Search) + N'%'
                      )
            """;

        List<AllRoleItemResponse> roles = (await connection.QueryAsync<AllRoleItemResponse>(
            new CommandDefinition(sql, new { Search = search }, cancellationToken: cancellationToken))).AsList();

        return roles;
    }
}
