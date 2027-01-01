using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.DeleteOffer;

internal sealed class DeleteOfferCommandHandler(IPersonalizedOfferCommandRepository offers, IPersonalizedOfferEventCommandRepository offerEvents, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteOfferCommand>
{
    public async Task<Result> Handle(DeleteOfferCommand request, CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await offers.GetByIdAsync(request.Id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        await offerEvents.DeleteForOfferAsync(offer.Id, cancellationToken);
        offers.Delete(offer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
