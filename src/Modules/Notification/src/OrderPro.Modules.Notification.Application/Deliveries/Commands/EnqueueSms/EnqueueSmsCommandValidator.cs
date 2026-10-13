using FluentValidation;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueSms;

internal sealed class EnqueueSmsCommandValidator : AbstractValidator<EnqueueSmsCommand>
{
    public EnqueueSmsCommandValidator()
    {
        RuleFor(x => x.Message).NotEmpty().MaximumLength(400);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(DeliveryKeys.MaxBaseLength);
    }
}
