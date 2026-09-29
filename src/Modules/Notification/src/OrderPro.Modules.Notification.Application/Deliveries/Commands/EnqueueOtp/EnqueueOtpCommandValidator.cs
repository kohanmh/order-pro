using FluentValidation;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueOtp;

internal sealed class EnqueueOtpCommandValidator : AbstractValidator<EnqueueOtpCommand>
{
    public EnqueueOtpCommandValidator()
    {
        RuleFor(x => x.Mobile).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(16);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
