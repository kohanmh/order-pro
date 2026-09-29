using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.RevokeUserDevice;

public sealed record RevokeUserDeviceCommand(Guid UserId, Guid DeviceId) : ICommand;

internal sealed class RevokeUserDeviceCommandHandler(IDeviceRepository devices, IUnitOfWork unitOfWork)
    : ICommandHandler<RevokeUserDeviceCommand>
{
    public async Task<Result> Handle(RevokeUserDeviceCommand request, CancellationToken cancellationToken)
    {
        Device? device = await devices.GetAsync(request.DeviceId, cancellationToken);
        if (device is null || device.UserId != request.UserId)
        {
            return Result.Failure(DeviceErrors.NotFound);
        }

        device.Revoke();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
