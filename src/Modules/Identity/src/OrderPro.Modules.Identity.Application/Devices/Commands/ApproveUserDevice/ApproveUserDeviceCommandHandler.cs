using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.ApproveUserDevice;

internal sealed class ApproveUserDeviceCommandHandler(
    IDeviceRepository devices,
    IDateTimeProvider clock,
    IRuntimeSettingReader runtimeSettings,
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
        int maxActive = await EffectiveDeviceTrust.MaxActiveAsync(runtimeSettings, cancellationToken);
        Result approved = device.Approve(others, maxActive, clock.UtcNow);
        if (approved.IsFailure)
        {
            return approved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
