using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.ApproveUserDevice;

public sealed record ApproveUserDeviceCommand(Guid UserId, Guid DeviceId) : ICommand;

internal sealed class ApproveUserDeviceCommandHandler(
    IDeviceRepository devices,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ApproveUserDeviceCommand>
{
    public async Task<Result> Handle(ApproveUserDeviceCommand request, CancellationToken cancellationToken)
    {
        Device? device = await devices.GetAsync(request.DeviceId, cancellationToken);
        if (device is null || device.UserId != request.UserId)
        {
            return Result.Failure(DeviceErrors.NotFound);
        }

        int others = await devices.CountApprovedActiveAsync(request.UserId, device.Id, cancellationToken);
        Result approved = device.Approve(others, DeviceTrustPolicy.DefaultMaxActiveDevices, clock.UtcNow);
        if (approved.IsFailure)
        {
            return approved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
