using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;

internal sealed class GetOrderableBranchesQueryHandler(IAccessQueryRepository repository)
    : IQueryHandler<GetOrderableBranchesQuery, OrderableBranchesResponse>
{
    public async Task<Result<OrderableBranchesResponse>> Handle(
        GetOrderableBranchesQuery request,
        CancellationToken cancellationToken)
    {

        // Access only — do not load discount categories, address, or method restrictions.
        bool canOrder = await StoreOrderableAccess.CanOrderAsync(
            repository,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            request.Delegated,
            cancellationToken);

        if (!canOrder)
        {
            return Result.Failure<OrderableBranchesResponse>(CustomerErrors.NotFound(request.CustomerId));
        }

        OrderableBranchRow[] rows = (await repository.GetOrderableBranchLinksAsync(request.StoreId, cancellationToken)).ToArray();
        OrderableBranchItem[] branches =
        [
            .. rows
                .Where(row => row.VendorBranchId != Guid.Empty)
                .Select(row => new OrderableBranchItem(row.VendorBranchId, row.VendorId))
        ];
        return new OrderableBranchesResponse(
            request.CustomerId,
            request.StoreId,
            [.. branches.Select(branch => branch.VendorBranchId)],
            branches);
    }
}
