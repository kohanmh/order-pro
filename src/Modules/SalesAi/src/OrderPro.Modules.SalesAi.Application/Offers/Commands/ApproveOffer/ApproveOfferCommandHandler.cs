using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ApproveOffer;

internal sealed class ApproveOfferCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<ApproveOfferCommand>
{
    public async Task<Result> Handle(ApproveOfferCommand request, CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await store.GetOfferAsync(request.Id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result changed = offer.ManagerApprove();
        if (changed.IsFailure)
        {
            return changed;
        }

        store.AddOfferEvent(PersonalizedOfferEvent.Record(offer.Id, OfferEventKind.ManagerApproved, clock.UtcNow));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
