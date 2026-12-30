using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Methods;

internal static class OrderMethodBranchFilter
{
    public static async Task<Result<Guid[]?>> AllowedIdsAsync(
        IPricingAvailabilityApi pricing,
        Guid? vendorBranchId,
        bool payment,
        CancellationToken cancellationToken)
    {
        if (vendorBranchId is not Guid id || id == Guid.Empty)
        {
            return Result.Success<Guid[]?>(null);
        }

        Result<PricingVendorBranchMethodRestrictions> restrictions =
            await pricing.GetVendorBranchMethodRestrictionsAsync(id, cancellationToken);
        if (restrictions.IsFailure)
        {
            return Result.Failure<Guid[]?>(OrderingErrors.PricingQuoteFailed);
        }

        IReadOnlyList<Guid>? ids = payment
            ? restrictions.Value.PaymentMethodIds
            : restrictions.Value.DeliveryMethodIds;
        return Result.Success<Guid[]?>(ids is null ? null : [.. ids]);
    }
}
