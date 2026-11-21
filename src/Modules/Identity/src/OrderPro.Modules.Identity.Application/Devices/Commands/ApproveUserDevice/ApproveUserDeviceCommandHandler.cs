using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.ApproveUserDevice;

internal sealed class ApproveUserDeviceCommandHandler(
    IDeviceRepository devices,
    IDeviceAccessControlRepository accessControls,
    IUserRepository users,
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

        User? user = await users.GetAsync(request.UserId, cancellationToken);
        int maxActive = DevicePolicy.MaxActive(user);
        int intervalHours = DevicePolicy.AccessIntervalHours(user);
        DateTime now = clock.UtcNow;
        int others = await devices.CountActiveAsync(
            request.UserId,
            device.AppClient,
            device.Id,
            cancellationToken);
        Result activated = device.Activate(others, maxActive, now);
        if (activated.IsFailure)
        {
            return activated;
        }

        Result switched = await DeviceAccessControlService.ApplyUserSwitchAsync(
            accessControls,
            request.UserId,
            device.Id,
            intervalHours,
            now,
            cancellationToken,
            devices,
            device.AppClient);
        if (switched.IsFailure)
        {
            return switched;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
