using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

internal sealed class GetReservationsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetReservationsQuery, PaginatedResult<ReservationAdminResponse>>
{
    public async Task<Result<PaginatedResult<ReservationAdminResponse>>> Handle(
        GetReservationsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, "");
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string fromSql =
            """
            FROM [inventory].StockReservations AS r
            WHERE (@Status IS NULL OR r.Status = @Status)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) {fromSql}", new { request.Status });
        List<ReservationAdminResponse> rows =
            (await connection.QueryAsync<ReservationAdminResponse>(
                $"""
                SELECT r.Id, r.StockId, r.OrderItemId, r.Quantity, r.Status, r.ExpiresAtUtc
                {fromSql}
                ORDER BY r.ExpiresAtUtc DESC
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
                """,
                new { request.Status, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();

        return new PaginatedResult<ReservationAdminResponse>(rows, page, pageSize, totalCount);
    }
}
