using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.RejectOffer;

internal sealed class RejectOfferCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<RejectOfferCommand>
{
    public async Task<Result> Handle(RejectOfferCommand request, CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await store.GetOfferAsync(request.Id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result changed = offer.ManagerReject();
        if (changed.IsFailure)
        {
            return changed;
        }

        store.AddOfferEvent(PersonalizedOfferEvent.Record(offer.Id, OfferEventKind.ManagerRejected, clock.UtcNow));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
