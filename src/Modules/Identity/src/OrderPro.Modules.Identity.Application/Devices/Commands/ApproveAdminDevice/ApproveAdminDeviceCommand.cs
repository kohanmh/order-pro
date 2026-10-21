using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using FluentValidation;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Domain.Devices;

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
    IDateTimeProvider clock,
    IRuntimeSettingReader runtimeSettings,
    IUnitOfWork unitOfWork) : ICommandHandler<ApproveAdminDeviceCommand>
{
    public async Task<Result> Handle(ApproveAdminDeviceCommand request, CancellationToken cancellationToken)
    {
        Device? device = await devices.GetAsync(request.DeviceId, cancellationToken);
        if (device is null)
        {
            return Result.Failure(DeviceErrors.NotFound);
        }

        int others = await devices.CountApprovedActiveAsync(device.UserId, device.Id, cancellationToken);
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
