using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.AppClients;
using OrderPro.Modules.Identity.Application.Devices;
using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevice;

internal sealed class GetAdminDeviceQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDeviceQuery, DeviceAdminResponse>
{
    public async Task<Result<DeviceAdminResponse>> Handle(
        GetAdminDeviceQuery request,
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
                d.InstallationId,
                d.DeviceName,
                d.Platform,
                d.AppClient,
                d.DeviceModel,
                d.OsVersion,
                d.AppVersion,
                d.IsActive,
                d.RegisteredAt,
                d.LastSeenAt,
                d.DeactivatedAt,
                d.CreatedAt,
                d.UpdatedAt
            FROM [identity].Devices AS d
            LEFT JOIN [identity].Users AS u ON u.Id = d.UserId
            WHERE d.Id = @Id;
            """;

        DeviceAdminRow? row = await connection.QuerySingleOrDefaultAsync<DeviceAdminRow>(sql, new { request.Id });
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
