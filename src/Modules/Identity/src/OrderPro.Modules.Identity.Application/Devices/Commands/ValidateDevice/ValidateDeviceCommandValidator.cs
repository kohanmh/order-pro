using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.ValidateDevice;

internal sealed class ValidateDeviceCommandValidator : AbstractValidator<ValidateDeviceCommand>
{
    public ValidateDeviceCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.InstallationId).NotEmpty();
        RuleFor(x => x.DeviceName).MaximumLength(150);
        RuleFor(x => x.DeviceModel).MaximumLength(150);
        RuleFor(x => x.OsVersion).MaximumLength(50);
        RuleFor(x => x.AppVersion).MaximumLength(50);
    }
}
