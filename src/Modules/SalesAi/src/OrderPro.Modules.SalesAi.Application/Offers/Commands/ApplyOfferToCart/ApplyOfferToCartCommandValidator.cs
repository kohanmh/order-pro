using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ApplyOfferToCart;

internal sealed class ApplyOfferToCartCommandValidator : AbstractValidator<ApplyOfferToCartCommand>
{
    public ApplyOfferToCartCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
