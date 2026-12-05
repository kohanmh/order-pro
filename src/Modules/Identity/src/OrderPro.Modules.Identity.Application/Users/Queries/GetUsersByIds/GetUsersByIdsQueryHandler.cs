using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;

internal sealed class GetUsersByIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetUsersByIdsQuery, IReadOnlyList<UserLookupResponse>>
{
    public async Task<Result<IReadOnlyList<UserLookupResponse>>> Handle(
        GetUsersByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<UserLookupResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                u.Id AS {nameof(UserLookupResponse.Id)},
                u.FirstName AS {nameof(UserLookupResponse.FirstName)},
                u.LastName AS {nameof(UserLookupResponse.LastName)},
                u.Mobile AS {nameof(UserLookupResponse.Mobile)}
            FROM [identity].Users AS u
            WHERE u.[Id] IN @Ids;
            """;

        List<UserLookupResponse> rows = (await connection.QueryAsync<UserLookupResponse>(
            new CommandDefinition(sql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();

        return rows;
    }
}
