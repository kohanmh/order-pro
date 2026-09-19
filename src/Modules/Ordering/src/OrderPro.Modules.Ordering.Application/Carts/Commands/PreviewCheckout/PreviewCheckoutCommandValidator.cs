using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

internal sealed class PreviewCheckoutCommandValidator : AbstractValidator<PreviewCheckoutCommand>
{
    public PreviewCheckoutCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.BearerToken).NotEmpty();
        RuleFor(x => x.CartId).NotEmpty();
    }
}
