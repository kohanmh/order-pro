using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts;

internal sealed class GetAdminCartsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminCartsQuery, IReadOnlyList<AdminCartResponse>>
{
    public async Task<Result<IReadOnlyList<AdminCartResponse>>> Handle(
        GetAdminCartsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (250)
                c.Id,
                c.UserId,
                c.CustomerId,
                c.StoreId,
                c.CouponCodes,
                c.CreatedAtUtc,
                c.UpdatedAtUtc
            FROM [ordering].Carts AS c
            WHERE (@CustomerId IS NULL OR c.CustomerId = @CustomerId)
            ORDER BY c.UpdatedAtUtc DESC, c.Id DESC;
            """;

        List<AdminCartResponse> rows = (await connection.QueryAsync<AdminCartResponse>(
            sql,
            new { request.CustomerId })).AsList();
        return rows;
    }
}
