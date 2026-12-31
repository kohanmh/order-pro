using OrderPro.Modules.Identity.Infrastructure.Devices.Queries;
using OrderPro.Modules.Identity.Application.Session.Queries.GetIdentitySession;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Identity.Application.Session.Queries;
using OrderPro.Modules.Identity.Application.Devices;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSession;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;

namespace OrderPro.Modules.Identity.Infrastructure.Sessions.Queries;

internal sealed class SessionAdminQueryRepository(IDapperQueryExecutor<IdentityQueryModule> executor) : ISessionAdminQueryRepository
{
    public Task<SessionAdminListRow?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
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
        return executor.QuerySingleOrDefaultAsync<SessionAdminListRow>(QueryConsistency.Strong, "identity.SessionAdmin.GetByIdAsync", sql, new { Id = id }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<SessionPageRow> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            $"""
            FROM [identity].Sessions AS s
            LEFT JOIN [identity].Users AS u ON u.[Id] = s.[UserId]
            LEFT JOIN [identity].Devices AS d ON d.[Id] = s.[DeviceId]
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR {DeviceDisplayNameSql.SessionListSearchSql}
                OR LOWER(ISNULL(s.[IpAddress], '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(s.[UserAgent], '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(s.[ClientType], '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(s.[Status], '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.[Mobile], '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.[Username], '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.[Email], '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.[FirstName], '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.[LastName], '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))))
                    LIKE '%' + LOWER(@Search) + '%'
                OR CONVERT(nvarchar(36), s.UserId) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), s.Id) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), s.DeviceId) LIKE '%' + @Search + '%'
            """;
        string dataSql =
            $"""
            SELECT
                s.Id,
                s.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                s.DeviceId,
                ISNULL(d.DeviceName, s.UserAgent) AS DeviceName,
                s.ClientType,
                s.Status,
                s.IpAddress,
                s.UserAgent,
                CAST(CASE
                    WHEN s.Status IN (N'Active', N'PendingDeviceValidation')
                         AND s.ExpiresAt > SYSUTCDATETIME()
                    THEN 1 ELSE 0 END AS bit) AS IsActive,
                s.CreatedAt AS CreatedAtUtc,
                s.LastActivityAt AS LastSeenUtc,
                s.ExpiresAt AS ExpiresAtUtc
            {baseSql}
            ORDER BY ISNULL(s.LastActivityAt, s.CreatedAt) DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        string countSql = $"SELECT COUNT(*) {baseSql};";
        return executor.QueryPageAsync<SessionPageRow>(QueryConsistency.Eventual, "identity.SessionAdmin.GetPageAsync", countSql + "\n" + dataSql, new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public Task<UserResponse?> GetSessionUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
             SELECT
                 Id AS {nameof(UserResponse.Id)},
                 FirstName AS {nameof(UserResponse.FirstName)},
                 LastName AS {nameof(UserResponse.LastName)},
                 Mobile AS {nameof(UserResponse.Mobile)},
                 Username AS {nameof(UserResponse.Username)},
                 Email AS {nameof(UserResponse.Email)},
                 Position AS {nameof(UserResponse.Position)},
                 EmailVerified AS {nameof(UserResponse.EmailVerified)},
                 MobileVerified AS {nameof(UserResponse.MobileVerified)},
                 CASE [Status]
                    WHEN 0 THEN N'در انتظار تایید'
                    WHEN 1 THEN N'فعال'
                    WHEN 2 THEN N'غیر فعال'
                    ELSE N'Unknown'
                END AS [{nameof(UserResponse.Status)}]
             FROM [identity].Users
             WHERE id = @UserId OR IdentityId = @UserId
             """;
        return executor.QuerySingleOrDefaultAsync<UserResponse>(QueryConsistency.Strong, "identity.SessionAdmin.GetSessionUserAsync", sql, new { UserId = userId }, cancellationToken);
    }

    public Task<BusinessContextRow?> GetBusinessContextAsync(Guid userId, string externalSessionId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (1)
                CustomerId,
                StoreId
            FROM [identity].Sessions
            WHERE UserId = @UserId
              AND ExternalSessionId = @ExternalSessionId
              AND Status IN (N'Active', N'PendingDeviceValidation')
            """;
        return executor.QuerySingleOrDefaultAsync<BusinessContextRow>(QueryConsistency.Strong, "identity.SessionAdmin.GetBusinessContextAsync", sql, new { UserId = userId, ExternalSessionId = externalSessionId }, cancellationToken);
    }
}
