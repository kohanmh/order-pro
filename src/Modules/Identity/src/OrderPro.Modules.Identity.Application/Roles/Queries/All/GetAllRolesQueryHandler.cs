using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.All;

internal sealed class GetAllRolesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAllRolesQuery, List<AllRoleItemResponse>>
{
    public async Task<Result<List<AllRoleItemResponse>>> Handle(
    GetAllRolesQuery request,
    CancellationToken cancellationToken)
    {
        await using DbConnection connection =
            await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            $"""
                SELECT
                    Id AS  {nameof(AllRoleItemResponse.Id)},
                    Name AS  {nameof(AllRoleItemResponse.Name)}
                FROM [identity].Roles
                WHERE IsActive = 1
            """;

        List<AllRoleItemResponse> roles = (await connection.QueryAsync<AllRoleItemResponse>(sql)).AsList();

        return roles;
    }
}
