using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Methods;

internal static class OrderMethodBranchFilter
{
    public static async Task<Result<Guid[]?>> AllowedIdsAsync(
        IPricingQuoteClient pricing,
        Guid? vendorBranchId,
        string bearer,
        bool payment,
        CancellationToken cancellationToken)
    {
        if (vendorBranchId is not Guid id || id == Guid.Empty)
        {
            return Result.Success<Guid[]?>(null);
        }

        Result<VendorBranchMethodRestrictions> restrictions =
            await pricing.GetMethodRestrictionsAsync(id, bearer, cancellationToken);
        if (restrictions.IsFailure)
        {
            return Result.Failure<Guid[]?>(restrictions.Error);
        }

        IReadOnlyList<Guid>? ids = payment
            ? restrictions.Value.PaymentMethodIds
            : restrictions.Value.DeliveryMethodIds;
        return Result.Success<Guid[]?>(ids is null ? null : [.. ids]);
    }
}
