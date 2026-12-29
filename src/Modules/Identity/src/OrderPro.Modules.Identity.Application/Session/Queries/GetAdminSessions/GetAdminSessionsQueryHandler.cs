using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Application.Devices;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;

internal sealed class GetAdminSessionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminSessionsQuery, PaginatedResult<SessionAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<SessionAdminItemResponse>>> Handle(
        GetAdminSessionsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string baseSql =
            $"""
            FROM [identity].Sessions AS s
            LEFT JOIN [identity].Users AS u ON u.[Id] = s.[UserId]
            LEFT JOIN [identity].Devices AS d ON d.[Id] = s.[DeviceId]
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR {DeviceDisplayName.SessionListSearchSql}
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

        var parameters = new
        {
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {baseSql};", parameters, cancellationToken: cancellationToken));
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

        List<SessionAdminListRow> rows = (await connection.QueryAsync<SessionAdminListRow>(new CommandDefinition(
            dataSql,
            parameters, cancellationToken: cancellationToken))).AsList();

        List<SessionAdminItemResponse> items =
        [
            .. rows.Select(row => new SessionAdminItemResponse(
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
                row.ExpiresAtUtc))
        ];

        return new PaginatedResult<SessionAdminItemResponse>(items, page, pageSize, totalCount);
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
