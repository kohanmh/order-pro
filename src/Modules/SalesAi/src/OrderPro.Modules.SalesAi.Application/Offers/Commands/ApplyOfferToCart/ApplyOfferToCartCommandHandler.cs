using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ApplyOfferToCart;

internal sealed class ApplyOfferToCartCommandHandler(
    ISalesAiRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ISalesCartClient cartClient) : ICommandHandler<ApplyOfferToCartCommand>
{
    public async Task<Result> Handle(ApplyOfferToCartCommand request, CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await store.GetOfferAsync(request.Id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        if (request.ExpectedCustomerId is Guid customerId && offer.CustomerId != customerId
            || request.StoreId is Guid expectedStoreId
                && offer.StoreId is Guid offerStoreId
                && offerStoreId != expectedStoreId
            || request.ExpectedUserId is Guid expectedUserId
                && offer.UserId is Guid offerUserId
                && offerUserId != expectedUserId)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result accepted = offer.Accept();
        if (accepted.IsFailure)
        {
            return accepted;
        }

        DateTime now = clock.UtcNow;
        store.AddOfferEvent(PersonalizedOfferEvent.Record(offer.Id, OfferEventKind.Accepted, now));

        if (request.StoreId is Guid storeId && storeId != Guid.Empty)
        {
            string key = string.IsNullOrWhiteSpace(request.IdempotencyKey)
                ? offer.Id.ToString("D")
                : request.IdempotencyKey.Trim();
            bool applied = await cartClient.AddProductsAsync(
                offer.CustomerId,
                storeId,
                [new SalesCartLine(offer.ProductId, 1)],
                key,
                cancellationToken);
            if (!applied)
            {
                return Result.Failure(SalesAiErrors.CartApplyFailed);
            }

            store.AddOfferEvent(PersonalizedOfferEvent.Record(offer.Id, OfferEventKind.AppliedToCart, now));
        }

        foreach (SalesOpportunity opportunity in await store.ListOpenOpportunitiesAsync(offer.CustomerId, cancellationToken))
        {
            if (opportunity.ProductId == offer.ProductId)
            {
                Result converted = opportunity.Accept();
                if (converted.IsFailure)
                {
                    return converted;
                }
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
