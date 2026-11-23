namespace OrderPro.Modules.Identity.Application.Devices.Commands.RevokeAdminDevice;

public sealed record RevokeAdminDeviceCommand(Guid DeviceId) : ICommand;
