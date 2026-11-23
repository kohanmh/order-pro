namespace OrderPro.Modules.Identity.Application.Devices.Commands.RevokeAdminDevice;

internal sealed class RevokeAdminDeviceCommandValidator : AbstractValidator<RevokeAdminDeviceCommand>
{
    public RevokeAdminDeviceCommandValidator()
    {
        RuleFor(x => x.DeviceId).NotEmpty();
    }
}
