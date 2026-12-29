using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal interface IDiscountEvaluationContextResolver
{
    Task<Result<DiscountEvaluationContext>> ResolveStorefrontAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        DiscountEvaluationPurpose purpose,
        DateTime evaluationTimeUtc,
        Guid? visitorVendorBranchId = null,
        IReadOnlyCollection<Guid>? productIds = null,
        IReadOnlyCollection<string>? couponCodes = null,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default);

    Task<Result<DiscountEvaluationContext>> ResolveCustomerAsync(
        Guid customerId,
        DiscountEvaluationPurpose purpose,
        DateTime evaluationTimeUtc,
        IReadOnlyCollection<string>? couponCodes = null,
        CancellationToken cancellationToken = default);
}
