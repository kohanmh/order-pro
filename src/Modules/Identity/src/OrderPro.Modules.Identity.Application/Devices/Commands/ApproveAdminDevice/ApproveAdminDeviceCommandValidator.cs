namespace OrderPro.Modules.Identity.Application.Devices.Commands.ApproveAdminDevice;

internal sealed class ApproveAdminDeviceCommandValidator : AbstractValidator<ApproveAdminDeviceCommand>
{
    public ApproveAdminDeviceCommandValidator()
    {
        RuleFor(x => x.DeviceId).NotEmpty();
    }
}
