using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.Modules.Identity.Application.Abstractions.Data;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.ApproveAdminDevice;

internal sealed class ApproveAdminDeviceCommandHandler(
    IDeviceCommandRepository devices,
    IDeviceAccessControlCommandRepository accessControls,
    IUserCommandRepository users,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ApproveAdminDeviceCommand>
{
    public async Task<Result> Handle(ApproveAdminDeviceCommand request, CancellationToken cancellationToken)
    {
        Device? device = await devices.GetByIdAsync(request.DeviceId, cancellationToken);
        if (device is null)
        {
            return Result.Failure(DeviceErrors.NotFound);
        }

        User? user = await users.GetByIdAsync(device.UserId, cancellationToken);
        int maxActive = DevicePolicy.MaxActive(user);
        int intervalHours = DevicePolicy.AccessIntervalHours(user);
        DateTime now = clock.UtcNow;
        int others = await devices.CountActiveAsync(
            device.UserId,
            device.AppClient,
            device.Id,
            cancellationToken);
        Result activated = device.Activate(others, maxActive, now);
        if (activated.IsFailure)
        {
            return activated;
        }

        await DeviceAccessControlService.ForceSwitchAsync(
            accessControls,
            device.UserId,
            device.Id,
            intervalHours,
            now,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
