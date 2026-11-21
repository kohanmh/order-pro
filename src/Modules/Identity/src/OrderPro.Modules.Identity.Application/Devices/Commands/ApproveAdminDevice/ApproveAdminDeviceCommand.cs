using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using FluentValidation;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.ApproveAdminDevice;

public sealed record ApproveAdminDeviceCommand(Guid DeviceId) : ICommand;

internal sealed class ApproveAdminDeviceCommandValidator : AbstractValidator<ApproveAdminDeviceCommand>
{
    public ApproveAdminDeviceCommandValidator()
    {
        RuleFor(x => x.DeviceId).NotEmpty();
    }
}

internal sealed class ApproveAdminDeviceCommandHandler(
    IDeviceRepository devices,
    IDeviceAccessControlRepository accessControls,
    IUserRepository users,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ApproveAdminDeviceCommand>
{
    public async Task<Result> Handle(ApproveAdminDeviceCommand request, CancellationToken cancellationToken)
    {
        Device? device = await devices.GetAsync(request.DeviceId, cancellationToken);
        if (device is null)
        {
            return Result.Failure(DeviceErrors.NotFound);
        }

        User? user = await users.GetAsync(device.UserId, cancellationToken);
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
