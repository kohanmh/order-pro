using FluentValidation;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueEmail;

internal sealed class EnqueueEmailCommandValidator : AbstractValidator<EnqueueEmailCommand>
{
    public EnqueueEmailCommandValidator()
    {
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(8000);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(DeliveryKeys.MaxBaseLength);
    }
}
