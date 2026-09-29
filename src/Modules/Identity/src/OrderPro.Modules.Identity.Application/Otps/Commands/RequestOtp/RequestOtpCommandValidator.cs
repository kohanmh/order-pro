using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;

internal sealed class RequestOtpCommandValidator : AbstractValidator<RequestOtpCommand>
{
    public RequestOtpCommandValidator()
    {
        RuleFor(command => command.Mobile).NotEmpty().MaximumLength(24);
    }
}
