using FluentValidation;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.RegisterPushSubscription;

internal sealed class RegisterPushSubscriptionCommandValidator : AbstractValidator<RegisterPushSubscriptionCommand>
{
    public RegisterPushSubscriptionCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Endpoint).NotEmpty().MaximumLength(500);
        RuleFor(x => x.P256dh).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Auth).NotEmpty().MaximumLength(255);
    }
}
