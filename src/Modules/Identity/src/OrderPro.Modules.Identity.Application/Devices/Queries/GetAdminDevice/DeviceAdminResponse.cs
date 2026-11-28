
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
namespace OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevice;

public sealed record DeviceAdminResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    Guid InstallationId,
    string? DeviceName,
    DevicePlatform Platform,
    string ClientApp,
    string? DeviceModel,
    string? OsVersion,
    string? AppVersion,
    bool IsActive,
    DateTime RegisteredAt,
    DateTime? LastSeenAt,
    DateTime? DeactivatedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);
