using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Application.AppClients;

using OrderPro.Modules.Identity.Application.Devices.Queries;

namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevice;

internal sealed class GetAdminDeviceQueryHandler(IDeviceAdminQueryRepository queries)
    : IQueryHandler<GetAdminDeviceQuery, DeviceAdminResponse>
{
    public async Task<Result<DeviceAdminResponse>> Handle(
        GetAdminDeviceQuery request,
        CancellationToken cancellationToken)
    {


        DeviceAdminRow? row = await queries.GetByIdAsync(request.Id, cancellationToken);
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
