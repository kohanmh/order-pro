using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Devices.Commands.RegisterDevice;

internal sealed class RegisterDeviceCommandValidator : AbstractValidator<RegisterDeviceCommand>
{
    public RegisterDeviceCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Platform).NotEmpty().MaximumLength(20);
        RuleFor(x => x.DeviceName).MaximumLength(150);
        RuleFor(x => x.DeviceModel).MaximumLength(150);
        RuleFor(x => x.OsVersion).MaximumLength(50);
        RuleFor(x => x.AppVersion).MaximumLength(50);
        RuleFor(x => x.PushToken).MaximumLength(4096);
    }
}
