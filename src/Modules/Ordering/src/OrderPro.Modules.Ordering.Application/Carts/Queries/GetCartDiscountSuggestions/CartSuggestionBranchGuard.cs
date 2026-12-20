using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Validates a requested suggestion branch before any candidate, pricing, or
/// inventory work. An empty cart is a successful empty page only when no
/// branch was requested.
/// </summary>
internal static class CartSuggestionBranchGuard
{
    public static Error? Validate(
        Guid? requestedBranchId,
        IReadOnlyCollection<Guid> assignedBranchIds,
        IReadOnlyCollection<Guid> cartBranchIds)
    {
        if (requestedBranchId is not Guid branchId)
        {
            return null;
        }

        if (branchId == Guid.Empty)
        {
            return CartErrors.InvalidSuggestionBranch;
        }

        if (!assignedBranchIds.Contains(branchId))
        {
            return CartErrors.InvalidSuggestionBranch;
        }

        if (!cartBranchIds.Contains(branchId))
        {
            return CartErrors.InvalidSuggestionBranch;
        }

        return null;
    }
}
