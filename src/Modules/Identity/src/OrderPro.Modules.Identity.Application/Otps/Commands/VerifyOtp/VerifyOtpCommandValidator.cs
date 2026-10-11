using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;

internal sealed class VerifyOtpCommandValidator : AbstractValidator<VerifyOtpCommand>
{
    public VerifyOtpCommandValidator()
    {
        RuleFor(command => command.ClientId).NotEmpty();
        RuleFor(command => command.Mobile).NotEmpty();
        RuleFor(command => command.Code).NotEmpty().MaximumLength(16);
        RuleFor(command => command.DeviceId).NotEmpty();
    }
}
