using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.DeleteOffer;

internal sealed class DeleteOfferCommandValidator : AbstractValidator<DeleteOfferCommand>
{
    public DeleteOfferCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
