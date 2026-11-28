using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminDriverLiabilities;

internal sealed class GetAdminDriverLiabilitiesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDriverLiabilitiesQuery, IReadOnlyList<DriverLiabilityResponse>>
{
    public async Task<Result<IReadOnlyList<DriverLiabilityResponse>>> Handle(
        GetAdminDriverLiabilitiesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (250)
                l.Id,
                l.DriverId,
                l.RouteId,
                l.OrderLineId,
                l.ProductId,
                l.Quantity,
                l.UnitPriceMinorUnits,
                l.AmountMinorUnits,
                l.Reason,
                l.Status,
                l.Note,
                l.RowVersion
            FROM [ordering].DriverLiabilities AS l
            ORDER BY l.CreatedAtUtc DESC, l.Id DESC;
            """;

        List<Row> rows = (await connection.QueryAsync<Row>(sql)).AsList();
        return rows.Select(row => new DriverLiabilityResponse(
            row.Id,
            row.DriverId,
            row.RouteId,
            row.OrderLineId,
            row.ProductId,
            row.Quantity,
            row.UnitPriceMinorUnits,
            row.AmountMinorUnits,
            OrderingStatusDisplay.DriverLiabilityReason(row.Reason),
            OrderingStatusDisplay.DriverLiability(row.Status),
            row.Note,
            RowVersionParser.ToBase64(row.RowVersion),
            false)).ToArray();
    }

    private sealed record Row(
        Guid Id,
        Guid DriverId,
        Guid RouteId,
        Guid OrderLineId,
        Guid ProductId,
        int Quantity,
        long UnitPriceMinorUnits,
        long AmountMinorUnits,
        string Reason,
        string Status,
        string Note,
        byte[] RowVersion);
}
