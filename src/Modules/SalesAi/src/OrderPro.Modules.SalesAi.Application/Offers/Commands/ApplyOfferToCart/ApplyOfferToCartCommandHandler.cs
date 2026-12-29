using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;
using OrderPro.Modules.SalesAi.Application.Offers;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ApplyOfferToCart;

internal sealed class ApplyOfferToCartCommandHandler(
    ISalesAiRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ISalesCartClient cartClient,
    StoreProductPurchasability purchasability) : ICommandHandler<ApplyOfferToCartCommand>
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

        DateTime now = clock.UtcNow;
        if (request.StoreId is Guid checkedStoreId && checkedStoreId != Guid.Empty && offer.ProductId != Guid.Empty)
        {
            StorePurchaseCheck purchase = await purchasability.CheckAsync(
                new StorePurchaseScope(
                    request.ExpectedUserId ?? offer.UserId ?? Guid.Empty,
                    offer.CustomerId,
                    checkedStoreId,
                    offer.ProductId,
                    Math.Max(1, offer.SuggestedQuantity),
                    request.VisitorSession),
                cancellationToken);
            if (purchase.Status != StorePurchaseStatus.Purchasable)
            {
                return Result.Failure(StoreProductPurchasability.ToError(purchase));
            }
        }

        bool alreadyAccepted = offer.Status is OfferStatus.Accepted or OfferStatus.Applied;
        if (!alreadyAccepted)
        {
            Result accepted = offer.Accept();
            if (accepted.IsFailure)
            {
                return accepted;
            }

            store.AddOfferEvent(PersonalizedOfferEvent.Record(offer.Id, OfferEventKind.Accepted, now));
        }

        if (request.StoreId is Guid storeId && storeId != Guid.Empty)
        {
            string key = string.IsNullOrWhiteSpace(request.IdempotencyKey)
                ? offer.Id.ToString("D")
                : request.IdempotencyKey.Trim();
            bool applied = await cartClient.AddProductsAsync(
                offer.CustomerId,
                storeId,
                [new SalesCartLine(offer.ProductId, Math.Max(1, offer.SuggestedQuantity))],
                key,
                cancellationToken);
            if (!applied)
            {
                return Result.Failure(SalesAiErrors.CartApplyFailed);
            }

            bool alreadyApplied = offer.Status == OfferStatus.Applied;
            Result marked = offer.Apply(now);
            if (marked.IsFailure)
            {
                return marked;
            }

            if (!alreadyApplied)
            {
                store.AddOfferEvent(PersonalizedOfferEvent.Record(offer.Id, OfferEventKind.AppliedToCart, now));
            }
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
