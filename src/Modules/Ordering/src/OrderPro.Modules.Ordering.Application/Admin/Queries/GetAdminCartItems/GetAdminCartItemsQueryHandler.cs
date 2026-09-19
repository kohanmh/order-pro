using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;

internal sealed class GetAdminCartItemsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminCartItemsQuery, IReadOnlyList<AdminCartItemResponse>>
{
    public async Task<Result<IReadOnlyList<AdminCartItemResponse>>> Handle(
        GetAdminCartItemsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (250)
                i.Id,
                i.CartId,
                i.ProductId,
                i.VendorProductId,
                i.VendorId,
                i.VendorBranchId,
                i.Quantity,
                i.UnitPriceMinorUnits,
                i.Currency
            FROM [ordering].CartItems AS i
            INNER JOIN [ordering].Carts AS c ON c.Id = i.CartId
            WHERE (@CartId IS NULL OR i.CartId = @CartId)
            ORDER BY i.Id;
            """;

        List<AdminCartItemResponse> rows = (await connection.QueryAsync<AdminCartItemResponse>(
            sql,
            new { request.CartId })).AsList();
        return rows;
    }
}
