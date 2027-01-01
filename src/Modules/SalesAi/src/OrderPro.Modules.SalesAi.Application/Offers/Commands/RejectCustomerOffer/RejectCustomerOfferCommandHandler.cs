using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.RejectCustomerOffer;

internal sealed class RejectCustomerOfferCommandHandler(
    IPersonalizedOfferCommandRepository offers, IPersonalizedOfferEventCommandRepository offerEvents,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<RejectCustomerOfferCommand>
{
    public async Task<Result> Handle(
        RejectCustomerOfferCommand request,
        CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await offers.GetByIdAsync(request.Id, cancellationToken);
        if (offer is null
            || offer.CustomerId != request.CustomerId
            || offer.StoreId is Guid storeId && storeId != request.StoreId
            || offer.UserId is Guid userId && userId != request.UserId)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        DateTime now = clock.UtcNow;
        Result rejected = offer.Reject(now);
        if (rejected.IsFailure)
        {
            return rejected;
        }

        offerEvents.Add(PersonalizedOfferEvent.Record(offer.Id, OfferEventKind.Rejected, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
