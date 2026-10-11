using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.ApproveUserDevice;

public sealed record ApproveUserDeviceCommand(Guid UserId, Guid DeviceId) : ICommand;
