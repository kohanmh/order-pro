using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipments;

internal sealed class GetShipmentsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetShipmentsQuery, IReadOnlyList<ShipmentResponse>>
{
    public async Task<Result<IReadOnlyList<ShipmentResponse>>> Handle(
        GetShipmentsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse(request.Status, true, out ShipmentStatus parsed))
        {
            status = parsed.ToString();
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.ShipmentStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.Id,
                s.ShipmentNumber,
                s.OrderId,
                s.RouteStopId,
                s.WarehouseId,
                s.WarehouseCode,
                s.Status,
                s.PackedAtUtc,
                s.ShippedAtUtc,
                s.DeliveredAtUtc,
                s.RowVersion
            FROM [ordering].Shipments AS s
            WHERE (@OrderId IS NULL OR s.OrderId = @OrderId)
              AND (@Status IS NULL OR s.Status = @Status)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR ISNULL(s.ShipmentNumber, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(s.WarehouseCode, N'') LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(32), s.Status) LIKE N'%' + @Search + N'%'
                    OR (@HasStatusMatch = 1 AND s.Status IN @Statuses)
                  )
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC;
            """;

        List<ShipmentRow> rows = (await connection.QueryAsync<ShipmentRow>(
            new CommandDefinition(
                sql,
                new
                {
                    request.OrderId,
                    Status = status,
                    Search = search,
                    HasStatusMatch = hasStatusMatch ? 1 : 0,
                    Statuses = hasStatusMatch ? matchedStatuses : [string.Empty]
                },
                cancellationToken: cancellationToken))).AsList();
        return (await ShipmentReadComposer.LoadAsync(connection, rows, cancellationToken)).ToArray();
    }
}
