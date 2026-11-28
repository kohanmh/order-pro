using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.Modules.Identity.Application.Devices.Commands.RegisterDevice;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.ValidateDevice;

public sealed record ValidateDeviceCommand(
    Guid UserId,
    AppClient AppClient,
    Guid InstallationId,
    string? DeviceName = null,
    string? DeviceModel = null,
    string? OsVersion = null,
    string? AppVersion = null,
    string? ExternalSessionId = null) : ICommand<RegisterDeviceResponse>;
