using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.RevokeUserDevice;

public sealed record RevokeUserDeviceCommand(Guid UserId, Guid DeviceId) : ICommand;
