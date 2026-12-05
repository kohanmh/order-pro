using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Queries.GetDriverLiabilities;

internal sealed class GetDriverLiabilitiesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetDriverLiabilitiesQuery, IReadOnlyList<DriverLiabilityResponse>>
{
    public async Task<Result<IReadOnlyList<DriverLiabilityResponse>>> Handle(
        GetDriverLiabilitiesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse(request.Status, true, out DriverLiabilityStatus parsed))
        {
            status = parsed.ToString();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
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
            WHERE (@DriverId IS NULL OR l.DriverId = @DriverId)
              AND (@Status IS NULL OR l.Status = @Status)
            ORDER BY l.CreatedAtUtc DESC, l.Id DESC;
            """;

        List<LiabilityRow> rows = (await connection.QueryAsync<LiabilityRow>(new CommandDefinition(
            sql,
            new { request.DriverId, Status = status }, cancellationToken: cancellationToken))).AsList();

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

    private sealed record LiabilityRow(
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
