using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Application.AppClients;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;

internal sealed class GetAdminDevicesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDevicesQuery, PaginatedResult<DeviceAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<DeviceAdminItemResponse>>> Handle(
        GetAdminDevicesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        Guid? userId = request.UserId is Guid id && id != Guid.Empty ? id : null;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            $"""
            FROM [identity].Devices AS d
            LEFT JOIN [identity].Users AS u ON u.Id = d.UserId
            WHERE
                (@UserId IS NULL OR d.UserId = @UserId)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR {DeviceDisplayName.DeviceListSearchSql}
                    OR LOWER(ISNULL(d.DeviceModel, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(d.Platform, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(d.AppClient, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR CONVERT(nvarchar(36), d.InstallationId) LIKE '%' + @Search + '%'
                    OR LOWER(ISNULL(u.Mobile, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(u.Username, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(u.Email, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(u.FirstName, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(u.LastName, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))))
                        LIKE '%' + LOWER(@Search) + '%'
                    OR CONVERT(nvarchar(36), d.UserId) LIKE '%' + @Search + '%'
                    OR CONVERT(nvarchar(36), d.Id) LIKE '%' + @Search + '%'
                )
            """;

        var parameters = new
        {
            Search = term,
            UserId = userId,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {baseSql};", parameters, cancellationToken: cancellationToken));
        string dataSql =
            $"""
            SELECT
                d.Id AS {nameof(DeviceAdminListRow.Id)},
                d.UserId AS {nameof(DeviceAdminListRow.UserId)},
                u.Mobile AS {nameof(DeviceAdminListRow.UserMobile)},
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS {nameof(DeviceAdminListRow.UserName)},
                d.InstallationId AS {nameof(DeviceAdminListRow.InstallationId)},
                d.DeviceName AS {nameof(DeviceAdminListRow.DeviceName)},
                d.Platform AS {nameof(DeviceAdminListRow.Platform)},
                d.AppClient AS {nameof(DeviceAdminListRow.AppClient)},
                d.DeviceModel AS {nameof(DeviceAdminListRow.DeviceModel)},
                d.IsActive AS {nameof(DeviceAdminListRow.IsActive)},
                d.LastSeenAt AS {nameof(DeviceAdminListRow.LastSeenAt)},
                d.RegisteredAt AS {nameof(DeviceAdminListRow.RegisteredAt)}
            {baseSql}
            ORDER BY d.[LastSeenAt] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<DeviceAdminListRow> rows = (await connection.QueryAsync<DeviceAdminListRow>(new CommandDefinition(
            dataSql,
            parameters, cancellationToken: cancellationToken))).AsList();
        List<DeviceAdminItemResponse> items =
        [
            .. rows.Select(row => new DeviceAdminItemResponse(
                row.Id,
                row.UserId,
                row.UserMobile,
                row.UserName,
                row.InstallationId,
                DeviceDisplayName.ForList(row.DeviceName),
                DeviceApplication.TryParsePlatform(row.Platform, out DevicePlatform platform)
                    ? DeviceApplication.ToApiName(platform)
                    : row.Platform,
                FormatClientApp(row.AppClient),
                row.DeviceModel,
                row.IsActive,
                row.LastSeenAt,
                row.RegisteredAt))
        ];
        return new PaginatedResult<DeviceAdminItemResponse>(items, page, pageSize, totalCount);
    }

    private static string FormatClientApp(string? value) =>
        AppClientMapping.TryParse(value, out AppClient appClient)
            ? AppClientMapping.ToApiName(appClient)
            : (value ?? string.Empty).Trim().ToLowerInvariant();
}

internal sealed record DeviceAdminListRow(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    Guid InstallationId,
    string? DeviceName,
    string Platform,
    string? AppClient,
    string? DeviceModel,
    bool IsActive,
    DateTime? LastSeenAt,
    DateTime RegisteredAt);
