using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Offers;
using OrderPro.Modules.SalesAi.Application.Policies;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.UpdateOffer;

internal sealed class UpdateOfferCommandHandler(
    ISalesPolicyCommandRepository policyRepository, IPersonalizedOfferCommandRepository offers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ICatalogQueryApi catalog,
    StoreProductPurchasability purchasability) : ICommandHandler<UpdateOfferCommand>
{
    public async Task<Result> Handle(UpdateOfferCommand request, CancellationToken cancellationToken)
    {
        PersonalizedOffer? offer = await offers.GetByIdAsync(request.Id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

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
                return productCheck;
            }
        }

        Result<OfferKind> kind = OfferCommandSupport.ParseKind(request.OfferKind);
        if (kind.IsFailure)
        {
            return Result.Failure(kind.Error);
        }

        Result<OfferStatus> status = OfferCommandSupport.ParseStatus(request.Status);
        if (status.IsFailure)
        {
            return Result.Failure(status.Error);
        }

        Result<OfferApprovalStatus> approval = OfferCommandSupport.ParseApproval(request.ApprovalStatus);
        if (approval.IsFailure)
        {
            return Result.Failure(approval.Error);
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

        Result updated = offer.Update(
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
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
