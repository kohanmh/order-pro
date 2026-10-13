using FluentValidation;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;

internal sealed class EnqueuePushCommandValidator : AbstractValidator<EnqueuePushCommand>
{
    public EnqueuePushCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(DeliveryKeys.MaxBaseLength);
        RuleFor(x => x.ClickPath).MaximumLength(500);
        RuleFor(x => x.MediaPath).MaximumLength(1000);
    }
}
