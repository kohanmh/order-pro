using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserSummary;

internal sealed class GetUserSummaryQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetUserSummaryQuery, UserSummaryResponse>
{
    public async Task<Result<UserSummaryResponse>> Handle(
        GetUserSummaryQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
            SELECT
                u.[Id] AS {nameof(UserSummaryResponse.Id)},
                u.[FirstName] AS {nameof(UserSummaryResponse.FirstName)},
                u.[LastName] AS {nameof(UserSummaryResponse.LastName)},
                CASE u.[Status]
                    WHEN 0 THEN N'در انتظار تایید'
                    WHEN 1 THEN N'فعال'
                    WHEN 2 THEN N'غیر فعال'
                    ELSE N'Unknown'
                END AS [{nameof(UserSummaryResponse.Status)}]
            FROM [identity].[Users] AS u
            WHERE u.[Id] = @UserId;
            """;

        UserSummaryResponse? summary = await connection.QuerySingleOrDefaultAsync<UserSummaryResponse>(
            new CommandDefinition(sql, new { request.UserId }, cancellationToken: cancellationToken));

        if (summary is null)
        {
            return Result.Failure<UserSummaryResponse>(UserErrors.NotFound(request.UserId));
        }

        return summary;
    }
}
