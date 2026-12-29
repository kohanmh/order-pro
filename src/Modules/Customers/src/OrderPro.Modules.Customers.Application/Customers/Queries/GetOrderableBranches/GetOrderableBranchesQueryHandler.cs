using OrderPro.Modules.Customers.Domain.Customers;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;

internal sealed class GetOrderableBranchesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetOrderableBranchesQuery, OrderableBranchesResponse>
{
    public async Task<Result<OrderableBranchesResponse>> Handle(
        GetOrderableBranchesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        // Access only — do not load discount categories, address, or method restrictions.
        bool canOrder = await StoreOrderableAccess.CanOrderAsync(
            connection,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            request.Delegated,
            cancellationToken);

        if (!canOrder)
        {
            return Result.Failure<OrderableBranchesResponse>(CustomerErrors.NotFound(request.CustomerId));
        }

        const string sql =
            """
            SELECT DISTINCT VendorBranchId, VendorId
            FROM [customers].StoreVendorBranches
            WHERE StoreId = @StoreId
            ORDER BY VendorBranchId;
            """;

        BranchRow[] rows = (await connection.QueryAsync<BranchRow>(
            new CommandDefinition(sql, new { request.StoreId }, cancellationToken: cancellationToken))).ToArray();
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
        return new OrderableBranchesResponse(
            request.CustomerId,
            request.StoreId,
            [.. branches.Select(branch => branch.VendorBranchId)],
            branches);
    }

    private sealed record BranchRow(Guid VendorBranchId, Guid VendorId);
}
