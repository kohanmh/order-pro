using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;

internal sealed class GetAdminCartItemsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminCartItemsQuery, PaginatedResult<AdminCartItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminCartItemResponse>>> Handle(
        GetAdminCartItemsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, "");
        Guid? cartId = request.CartId is Guid id && id != Guid.Empty ? id : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [ordering].CartItems AS i
            WHERE (@CartId IS NULL OR i.CartId = @CartId)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { CartId = cartId }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                i.Id,
                i.CartId,
                i.ProductId,
                i.VendorProductId,
                i.VendorId,
                i.VendorBranchId,
                i.Quantity,
                i.UnitPriceMinorUnits,
                i.UnitPriceMinorUnits * i.Quantity AS TotalMinorUnits,
                i.Currency,
                i.PricedAtUtc
            {baseSql}
            ORDER BY i.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        var parameters = new { CartId = cartId, Offset = (page - 1) * pageSize, PageSize = pageSize };
        List<AdminCartItemResponse> items = (await connection.QueryAsync<AdminCartItemResponse>(
            new CommandDefinition(dataSql,
            parameters, cancellationToken: cancellationToken))).AsList();
        return new PaginatedResult<AdminCartItemResponse>(items, page, pageSize, totalCount);
    }
}
