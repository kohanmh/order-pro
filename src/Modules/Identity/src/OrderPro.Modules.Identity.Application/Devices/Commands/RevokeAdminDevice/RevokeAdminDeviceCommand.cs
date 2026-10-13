using FluentValidation;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.RevokeAdminDevice;

public sealed record RevokeAdminDeviceCommand(Guid DeviceId) : ICommand;

internal sealed class RevokeAdminDeviceCommandValidator : AbstractValidator<RevokeAdminDeviceCommand>
{
    public RevokeAdminDeviceCommandValidator()
    {
        RuleFor(x => x.DeviceId).NotEmpty();
    }
}

internal sealed class RevokeAdminDeviceCommandHandler(IDeviceRepository devices, IUnitOfWork unitOfWork)
    : ICommandHandler<RevokeAdminDeviceCommand>
{
    public async Task<Result> Handle(RevokeAdminDeviceCommand request, CancellationToken cancellationToken)
    {
        Device? device = await devices.GetAsync(request.DeviceId, cancellationToken);
        if (device is null)
        {
            return Result.Failure(DeviceErrors.NotFound);
        }

        device.Revoke();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
