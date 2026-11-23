namespace OrderPro.Modules.Identity.Application.Devices.Commands.ApproveAdminDevice;

public sealed record ApproveAdminDeviceCommand(Guid DeviceId) : ICommand;
