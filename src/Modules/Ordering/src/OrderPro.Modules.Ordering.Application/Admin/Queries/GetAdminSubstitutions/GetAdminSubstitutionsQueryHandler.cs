using OrderPro.Modules.Ordering.Domain;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminSubstitutions;

internal sealed class GetAdminSubstitutionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminSubstitutionsQuery, PaginatedResult<ProductSubstitutionResponse>>
{
    public async Task<Result<PaginatedResult<ProductSubstitutionResponse>>> Handle(
        GetAdminSubstitutionsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize,_) = PagingNormalizer.Normalize(request.Page, request.PageSize,"");
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int totalCount = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM [ordering].ProductSubstitutions;");
        const string sql =
            """
            SELECT
                s.Id,
                s.OrderLineId,
                s.SubstituteProductId,
                s.Quantity,
                s.UnitPriceMinorUnits,
                s.Status,
                s.Reason
            FROM [ordering].ProductSubstitutions AS s
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        List<ProductSubstitutionResponse> rows =
            (await connection.QueryAsync<ProductSubstitutionResponse>(
                sql,
                new { Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();
        List<ProductSubstitutionResponse> items =
        [
            .. rows.Select(row => row with { Status = OrderingStatusDisplay.Substitution(row.Status) })
        ];
        return new PaginatedResult<ProductSubstitutionResponse>(items, page, pageSize, totalCount);
    }
}
