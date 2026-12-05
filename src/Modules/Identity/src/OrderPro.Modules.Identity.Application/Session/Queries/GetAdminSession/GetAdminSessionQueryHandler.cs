using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Identity.Application.Devices;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSession;

internal sealed class GetAdminSessionQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminSessionQuery, SessionAdminItemResponse>
{
    public async Task<Result<SessionAdminItemResponse>> Handle(
        GetAdminSessionQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.[Id],
                s.[UserId],
                u.[Mobile] AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.[FirstName], '') + N' ' + ISNULL(u.[LastName], ''))) AS UserName,
                s.[DeviceId],
                ISNULL(d.[DeviceName], s.[UserAgent]) AS DeviceName,
                s.[ClientType],
                s.[Status],
                s.[IpAddress],
                s.[UserAgent],
                CAST(CASE
                    WHEN s.Status IN (N'Active', N'PendingDeviceValidation')
                         AND s.ExpiresAt > SYSUTCDATETIME()
                    THEN 1 ELSE 0 END AS bit) AS IsActive,
                s.[CreatedAt] AS CreatedAtUtc,
                s.[LastActivityAt] AS LastSeenUtc,
                s.[ExpiresAt] AS ExpiresAtUtc
            FROM [identity].Sessions AS s
            LEFT JOIN [identity].Users AS u ON u.Id = s.UserId
            LEFT JOIN [identity].Devices AS d ON d.Id = s.DeviceId
            WHERE s.[Id] = @Id;
            """;

        SessionAdminListRow? row =
            await connection.QuerySingleOrDefaultAsync<SessionAdminListRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<SessionAdminItemResponse>(SessionErrors.NotFound);
        }

        return new SessionAdminItemResponse(
            row.Id,
            row.UserId,
            row.UserMobile,
            row.UserName,
            row.DeviceId,
            DeviceDisplayName.ForList(row.DeviceName),
            row.ClientType,
            row.Status,
            row.IpAddress,
            row.UserAgent,
            row.IsActive,
            row.CreatedAtUtc,
            row.LastSeenUtc,
            row.ExpiresAtUtc);
    }
}

internal sealed record SessionAdminListRow(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    Guid? DeviceId,
    string? DeviceName,
    string ClientType,
    string Status,
    string? IpAddress,
    string? UserAgent,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? LastSeenUtc,
    DateTime ExpiresAtUtc);
