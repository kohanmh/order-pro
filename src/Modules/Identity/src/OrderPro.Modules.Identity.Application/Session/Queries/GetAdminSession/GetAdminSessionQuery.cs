using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSession;

public sealed record GetAdminSessionQuery(Guid Id) : IQuery<SessionAdminItemResponse>;

internal sealed class GetAdminSessionQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminSessionQuery, SessionAdminItemResponse>
{
    public async Task<Result<SessionAdminItemResponse>> Handle(
        GetAdminSessionQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                d.Id,
                d.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                d.DeviceName,
                d.IpAddress,
                d.IsActive,
                d.LastSeen AS LastSeenUtc
            FROM [identity].Devices AS d
            LEFT JOIN [identity].Users AS u ON u.Id = d.UserId
            WHERE d.Id = @Id;
            """;

        SessionAdminItemResponse? row =
            await connection.QuerySingleOrDefaultAsync<SessionAdminItemResponse>(sql, new { request.Id });
        return row is null
            ? Result.Failure<SessionAdminItemResponse>(DeviceErrors.NotFound)
            : row;
    }
}
