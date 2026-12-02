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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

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
            SELECT DISTINCT VendorBranchId
            FROM [customers].StoreVendorBranches
            WHERE StoreId = @StoreId
            ORDER BY VendorBranchId;
            """;

        Guid[] branches = (await connection.QueryAsync<Guid>(
            new CommandDefinition(sql, new { request.StoreId }, cancellationToken: cancellationToken))).ToArray();
        return new OrderableBranchesResponse(request.CustomerId, request.StoreId, branches);
    }
}
