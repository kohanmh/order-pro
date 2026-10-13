using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Installations;

namespace OrderPro.Modules.Identity.Application.Installations.Queries.GetAdminAppInstallation;

public sealed record GetAdminAppInstallationQuery(Guid Id) : IQuery<AppInstallationAdminResponse>;

public sealed record AppInstallationAdminResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    string DeviceId,
    string Platform,
    string UserAgent,
    bool IsActive,
    DateTime InstalledAtUtc,
    DateTime LastSeenUtc);

internal sealed class GetAdminAppInstallationQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminAppInstallationQuery, AppInstallationAdminResponse>
{
    public async Task<Result<AppInstallationAdminResponse>> Handle(
        GetAdminAppInstallationQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                i.Id,
                i.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                i.DeviceId,
                i.Platform,
                i.UserAgent,
                i.IsActive,
                i.InstalledAtUtc,
                i.LastSeenUtc
            FROM [identity].AppInstallations AS i
            LEFT JOIN [identity].Users AS u ON u.Id = i.UserId
            WHERE i.Id = @Id;
            """;

        AppInstallationAdminResponse? row =
            await connection.QuerySingleOrDefaultAsync<AppInstallationAdminResponse>(sql, new { request.Id });
        return row is null
            ? Result.Failure<AppInstallationAdminResponse>(AppInstallationErrors.NotFound)
            : row;
    }
}
