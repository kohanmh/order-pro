using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.AcceptOffer;

internal sealed class AcceptOfferCommandHandler(IPersonalizedOfferCommandRepository offers, IPersonalizedOfferEventCommandRepository offerEvents, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<AcceptOfferCommand>
{
    public async Task<Result> Handle(AcceptOfferCommand request, CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await offers.GetByIdAsync(request.Id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result changed = offer.Accept();
        if (changed.IsFailure)
        {
            return changed;
        }

        offerEvents.Add(PersonalizedOfferEvent.Record(offer.Id, OfferEventKind.Accepted, clock.UtcNow));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
