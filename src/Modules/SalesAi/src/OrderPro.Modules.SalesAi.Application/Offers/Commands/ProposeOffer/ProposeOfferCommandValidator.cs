using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ProposeOffer;

internal sealed class ProposeOfferCommandValidator : AbstractValidator<ProposeOfferCommand>
{
    public ProposeOfferCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.PolicyId).NotEmpty();
    }
}
