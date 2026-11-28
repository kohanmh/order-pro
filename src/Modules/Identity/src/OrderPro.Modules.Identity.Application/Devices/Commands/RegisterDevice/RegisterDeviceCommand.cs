
using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
namespace OrderPro.Modules.Identity.Application.Devices.Commands.RegisterDevice;

public sealed record RegisterDeviceCommand(
    Guid UserId,
    AppClient AppClient,
    string Platform,
    Guid? InstallationId = null,
    string? DeviceName = null,
    string? DeviceModel = null,
    string? OsVersion = null,
    string? AppVersion = null,
    string? PushToken = null,
    PushProvider PushProvider = PushProvider.Fcm,
    string? ExternalSessionId = null) : ICommand<RegisterDeviceResponse>;

public sealed record RegisterDeviceResponse(Guid Id, Guid InstallationId, DevicePlatform Platform, bool IsActive);
