using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Policies;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ProposeOffer;

internal sealed class ProposeOfferCommandHandler(
    ISalesAiRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICatalogProductClient catalog) : ICommandHandler<ProposeOfferCommand, Guid>
{
    public async Task<Result<Guid>> Handle(ProposeOfferCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        if (request.ProductId != Guid.Empty)
        {
            IReadOnlySet<Guid> existing = await catalog.FindExistingProductIdsAsync([request.ProductId], cancellationToken);
            if (!existing.Contains(request.ProductId))
            {
                store.AddDecision(SalesDecision.Record(
                    SalesDecisionKind.Offer,
                    request.CustomerId,
                    request.ProductId,
                    SalesDecisionOutcome.Blocked,
                    "policy-blocked: product is not orderable",
                    now));
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<Guid>(SalesAiErrors.ProductNotOrderable);
            }
        }

        IReadOnlyList<SalesPolicy> policies = await store.ListPoliciesAsync(cancellationToken);
        SalesPolicyRules rules = SalesPolicyEvaluator.Combine(policies, request.PolicyId);
        decimal discount = SalesPolicyEvaluator.DiscountPercent(request.ListPriceMinorUnits, request.Amount, request.DiscountPercent);
        Result discountOk = SalesPolicyEvaluator.DiscountAllowed(rules, discount);
        if (discountOk.IsFailure)
        {
            store.AddDecision(SalesDecision.Record(
                SalesDecisionKind.Offer,
                request.CustomerId,
                request.ProductId,
                SalesDecisionOutcome.Blocked,
                discountOk.Error.Description,
                now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<Guid>(discountOk.Error);
        }

        DateTime dayStart = now.Date;
        int offersToday = await store.CountOffersForCustomerOnUtcDateAsync(
            request.CustomerId,
            dayStart,
            dayStart.AddDays(1),
            cancellationToken);
        Result capOk = SalesPolicyEvaluator.DailyCapAllowed(rules, offersToday);
        if (capOk.IsFailure)
        {
            store.AddDecision(SalesDecision.Record(
                SalesDecisionKind.Offer,
                request.CustomerId,
                request.ProductId,
                SalesDecisionOutcome.Blocked,
                capOk.Error.Description,
                now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<Guid>(capOk.Error);
        }

        Result<PersonalizedOffer> created = PersonalizedOffer.Propose(request.CustomerId, request.ProductId, request.Amount, now);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddOffer(created.Value);
        store.AddOfferEvent(PersonalizedOfferEvent.Record(created.Value.Id, OfferEventKind.Proposed, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
