using OrderPro.Modules.Identity.Application.Devices;
using OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Identity.Application.Devices.Queries;
using OrderPro.Modules.Identity.Application.AppClients;
using OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevice;
using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Infrastructure.Devices.Queries;

internal sealed class DeviceAdminQueryRepository(IDapperQueryExecutor<IdentityQueryModule> executor) : IDeviceAdminQueryRepository
{
    public Task<DeviceAdminRow?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                d.[Id] AS {nameof(DeviceAdminRow.Id)},
                d.[UserId] AS {nameof(DeviceAdminRow.UserId)},
                u.Mobile AS {nameof(DeviceAdminRow.UserMobile)},
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS {nameof(DeviceAdminRow.UserName)},
                d.[InstallationId] AS {nameof(DeviceAdminRow.InstallationId)},
                d.[DeviceName] AS {nameof(DeviceAdminRow.DeviceName)},
                d.[Platform] AS {nameof(DeviceAdminRow.Platform)},
                d.[AppClient] AS {nameof(DeviceAdminRow.AppClient)},
                d.[DeviceModel] AS {nameof(DeviceAdminRow.DeviceModel)},
                d.[OsVersion] AS {nameof(DeviceAdminRow.OsVersion)},
                d.[AppVersion] AS {nameof(DeviceAdminRow.AppVersion)},
                d.[IsActive] AS {nameof(DeviceAdminRow.IsActive)},
                d.[RegisteredAt] AS {nameof(DeviceAdminRow.RegisteredAt)},
                d.[LastSeenAt] AS {nameof(DeviceAdminRow.LastSeenAt)},
                d.[DeactivatedAt] AS {nameof(DeviceAdminRow.DeactivatedAt)},
                d.[CreatedAt] AS {nameof(DeviceAdminRow.CreatedAt)},
                d.[UpdatedAt] AS {nameof(DeviceAdminRow.UpdatedAt)}
            FROM [identity].Devices AS d
            LEFT JOIN [identity].Users AS u ON u.[Id] = d.[UserId]
            WHERE d.[Id] = @Id;
            """;
        return executor.QuerySingleOrDefaultAsync<DeviceAdminRow>(QueryConsistency.Strong, "identity.DeviceAdmin.GetByIdAsync", sql, new { Id = id }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<DeviceAdminListRow> Items)> GetPageAsync(Guid? userId, string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            $"""
            FROM [identity].Devices AS d
            LEFT JOIN [identity].Users AS u ON u.Id = d.UserId
            WHERE
                (@UserId IS NULL OR d.UserId = @UserId)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR {DeviceDisplayNameSql.DeviceListSearchSql}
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
        string countSql = $"SELECT COUNT(*) {baseSql};";
        return executor.QueryPageAsync<DeviceAdminListRow>(QueryConsistency.Eventual, "identity.DeviceAdmin.GetPageAsync", countSql + "\n" + dataSql, new { Search = term, UserId = userId, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public Task<int?> GetMaxActiveDevicesAsync(Guid userId, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<int?>(QueryConsistency.Strong, "identity.DeviceAdmin.GetMaxActiveDevicesAsync",
            "SELECT MaxActiveDevices FROM [identity].Users WHERE Id = @UserId;", new { UserId = userId }, cancellationToken);

    public Task<Guid?> GetAllowedDeviceAsync(Guid userId, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<Guid?>(QueryConsistency.Strong, "identity.DeviceAdmin.GetAllowedDeviceAsync",
            "SELECT AllowedDeviceId FROM [identity].DeviceAccessControls WHERE UserId = @UserId;", new { UserId = userId }, cancellationToken);

    public Task<IReadOnlyList<UserDeviceRow>> GetUserDevicesAsync(Guid userId, AppClient appClient, CancellationToken cancellationToken) =>
        executor.QueryAsync<UserDeviceRow>(QueryConsistency.Strong, "identity.DeviceAdmin.GetUserDevicesAsync",
            """
            SELECT Id, InstallationId, DeviceName, Platform, IsActive, RegisteredAt, LastSeenAt
            FROM [identity].Devices
            WHERE UserId = @UserId AND AppClient = @AppClient
            ORDER BY IsActive DESC, LastSeenAt DESC;
            """, new { UserId = userId, AppClient = appClient.ToString() }, cancellationToken);
}
