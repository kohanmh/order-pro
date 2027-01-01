using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;

internal sealed class GetOrderableBranchesQueryHandler(IAccessQueryRepository repository, IStoreDelegationScope delegation)
    : IQueryHandler<GetOrderableBranchesQuery, OrderableBranchesResponse>
{
    public async Task<Result<OrderableBranchesResponse>> Handle(
        GetOrderableBranchesQuery request,
        CancellationToken cancellationToken)
    {
        // Access only — do not load discount categories, address, or method restrictions.
        Result access = await StoreOrderableAccess.CanOrderAsync(
            repository,
            delegation,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            request.Delegated,
            cancellationToken);

        if (access.IsFailure)
        {
            return Result.Failure<OrderableBranchesResponse>(CustomerErrors.NotFound(request.CustomerId));
        }

        OrderableBranchRow[] rows = (await repository.GetOrderableBranchLinksAsync(request.StoreId, cancellationToken)).ToArray();
        bool ambiguous = rows
            .Where(row => row.VendorId != Guid.Empty && row.VendorBranchId != Guid.Empty)
            .GroupBy(row => row.VendorId)
            .Any(group => group.Select(row => row.VendorBranchId).Distinct().Skip(1).Any());
        if (ambiguous)
        {
            return Result.Failure<OrderableBranchesResponse>(CustomerErrors.OrderableBranchAmbiguous);
        }

        OrderableBranchItem[] branches =
        [
            .. rows
                .Where(row => row.VendorBranchId != Guid.Empty)
                .Select(row => new OrderableBranchItem(row.VendorBranchId, row.VendorId))
        ];
        if (request.RequireVendorMapping && (branches.Length == 0 || branches.Any(branch => branch.VendorId == Guid.Empty)))
        {
            return Result.Failure<OrderableBranchesResponse>(Error.Problem(
                "Customers.OrderableBranchVendorMappingMissing",
                "Orderable branches are missing vendor mapping."));
        }

        return new OrderableBranchesResponse(
            request.CustomerId,
            request.StoreId,
            [.. branches.Select(branch => branch.VendorBranchId)],
            branches);
    }
}
