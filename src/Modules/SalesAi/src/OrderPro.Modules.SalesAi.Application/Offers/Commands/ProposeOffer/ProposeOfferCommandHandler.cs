using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Offers;
using OrderPro.Modules.SalesAi.Application.Policies;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ProposeOffer;

internal sealed class ProposeOfferCommandHandler(
    IPersonalizedOfferCommandRepository offers, ISalesDecisionCommandRepository decisions, ISalesPolicyCommandRepository policyRepository, IPersonalizedOfferEventCommandRepository offerEvents,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICatalogQueryApi catalog,
    StoreProductPurchasability purchasability) : ICommandHandler<ProposeOfferCommand, Guid>
{
    public async Task<Result<Guid>> Handle(ProposeOfferCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        Guid? productId = request.ProductId is Guid id && id != Guid.Empty ? id : null;
        if (productId is Guid catalogId)
        {
            Result productCheck = await OfferProductGate.EnsureAsync(
                catalog,
                purchasability,
                catalogId,
                request.CustomerId,
                request.StoreId,
                request.UserId,
                request.SuggestedQuantity,
                request.VisitorSession,
                cancellationToken);
            if (productCheck.IsFailure)
            {
                decisions.Add(SalesDecision.Record(
                    SalesDecisionKind.Offer,
                    request.CustomerId,
                    catalogId,
                    SalesDecisionOutcome.Blocked,
                    productCheck.Error.Code,
                    now));
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<Guid>(productCheck.Error);
            }
        }

        Result<OfferKind> kind = OfferCommandSupport.ParseKind(request.OfferKind);
        if (kind.IsFailure)
        {
            return Result.Failure<Guid>(kind.Error);
        }

        Result<OfferStatus> status = OfferCommandSupport.ParseStatus(request.Status);
        if (status.IsFailure)
        {
            return Result.Failure<Guid>(status.Error);
        }

        Result<OfferApprovalStatus> approval = OfferCommandSupport.ParseApproval(request.ApprovalStatus);
        if (approval.IsFailure)
        {
            return Result.Failure<Guid>(approval.Error);
        }

        IReadOnlyList<SalesPolicy> policies = await policyRepository.ListPoliciesAsync(cancellationToken);
        SalesPolicyRules rules = SalesPolicyEvaluator.Combine(policies, request.PolicyId);
        decimal discount = SalesPolicyEvaluator.DiscountPercent(
            request.ListPriceMinorUnits,
            request.Amount,
            request.DiscountPercent);
        (decimal amount, decimal boundedDiscount) = SalesPolicyEvaluator.BoundOfferPrice(
            rules,
            request.ListPriceMinorUnits,
            request.Amount,
            discount);

        DateTime dayStart = now.Date;
        int offersToday = await offers.CountOffersForCustomerOnUtcDateAsync(
            request.CustomerId,
            dayStart,
            dayStart.AddDays(1),
            cancellationToken);
        Result capOk = SalesPolicyEvaluator.DailyCapAllowed(rules, offersToday);
        if (capOk.IsFailure)
        {
            decisions.Add(SalesDecision.Record(
                SalesDecisionKind.Offer,
                request.CustomerId,
                productId,
                SalesDecisionOutcome.Blocked,
                capOk.Error.Description,
                now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<Guid>(capOk.Error);
        }

        Result<PersonalizedOffer> created = PersonalizedOffer.Propose(
            request.CustomerId,
            productId,
            amount,
            now,
            request.StoreId,
            request.UserId,
            request.PolicyId,
            request.OpportunityId,
            kind.Value,
            request.ListPriceMinorUnits,
            boundedDiscount,
            request.SuggestedQuantity,
            request.Pitch,
            request.Reason,
            request.TermsJson,
            request.ExpiresAtUtc,
            status.Value,
            approval.Value);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        offers.Add(created.Value);
        offerEvents.Add(PersonalizedOfferEvent.Record(created.Value.Id, OfferEventKind.Proposed, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
