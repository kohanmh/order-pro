using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.UpdateOffer;

internal sealed class UpdateOfferCommandValidator : AbstractValidator<UpdateOfferCommand>
{
    public UpdateOfferCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
    }
}
