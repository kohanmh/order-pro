using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Identity.Application.AppClients;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevice;

internal sealed class GetAdminDeviceQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDeviceQuery, DeviceAdminResponse>
{
    public async Task<Result<DeviceAdminResponse>> Handle(
        GetAdminDeviceQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        DeviceAdminRow? row = await connection.QuerySingleOrDefaultAsync<DeviceAdminRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<DeviceAdminResponse>(DeviceErrors.NotFound);
        }

        return new DeviceAdminResponse(
            row.Id,
            row.UserId,
            row.UserMobile,
            row.UserName,
            row.InstallationId,
            DeviceDisplayName.ForList(row.DeviceName),
            ParsePlatform(row.Platform),
            FormatClientApp(row.AppClient),
            row.DeviceModel,
            row.OsVersion,
            row.AppVersion,
            row.IsActive,
            row.RegisteredAt,
            row.LastSeenAt,
            row.DeactivatedAt,
            row.CreatedAt,
            row.UpdatedAt);
    }

    private static DevicePlatform ParsePlatform(string? value) =>
        DeviceApplication.TryParsePlatform(value, out DevicePlatform platform)
            ? platform
            : DevicePlatform.Web;

    private static string FormatClientApp(string? value) =>
        AppClientMapping.TryParse(value, out AppClient appClient)
            ? AppClientMapping.ToApiName(appClient)
            : (value ?? string.Empty).Trim().ToLowerInvariant();
}

internal sealed record DeviceAdminRow(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    Guid InstallationId,
    string? DeviceName,
    string Platform,
    string? AppClient,
    string? DeviceModel,
    string? OsVersion,
    string? AppVersion,
    bool IsActive,
    DateTime RegisteredAt,
    DateTime? LastSeenAt,
    DateTime? DeactivatedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);
