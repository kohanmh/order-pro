using System.Data;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

internal sealed class GetOrdersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerRuleClient customerRules)
    : IQueryHandler<GetOrdersQuery, GetOrdersPageResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;
    private static readonly string[] EmptyStatuses = ["__none__"];

    public async Task<Result<GetOrdersPageResponse>> Handle(
        GetOrdersQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<GetOrdersPageResponse>(OrderingErrors.ActorRequired);
        }

        if (!request.CustomerId.HasValue || request.CustomerId == Guid.Empty)
        {
            return Result.Failure<GetOrdersPageResponse>(OrderErrors.CustomerRequired);
        }

        if (!request.StoreId.HasValue || request.StoreId == Guid.Empty)
        {
            return Result.Failure<GetOrdersPageResponse>(OrderErrors.StoreRequired);
        }

        Result<CustomerDiscountFacts> audience = await customerRules.GetAsync(
            request.CustomerId.Value,
            request.StoreId.Value,
            request.BearerToken,
            cancellationToken);
        if (audience.IsFailure)
        {
            return Result.Failure<GetOrdersPageResponse>(audience.Error);
        }

        cancellationToken.ThrowIfCancellationRequested();

        int limit = request.Limit <= 0
            ? DefaultLimit
            : Math.Min(request.Limit, MaxLimit);

        var cursor = OrderSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<GetOrdersPageResponse>(OrderErrors.InvalidCursor);
        }

        Result<string[]> statuses = ParseStatuses(request.Status);
        if (statuses.IsFailure)
        {
            return Result.Failure<GetOrdersPageResponse>(statuses.Error);
        }

        string? search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        if (search is { Length: > 100 })
        {
            search = search[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (@Take)
                o.Id,
                o.CustomerId,
                o.StoreId,
                o.Status,
                o.TotalMinorUnits,
                o.Currency,
                o.CreatedAtUtc,
                o.SubtotalMinorUnits,
                o.DiscountMinorUnits,
                o.TaxMinorUnits,
                o.CustomerNameSnapshot,
                o.StoreNameSnapshot,
                o.VendorNameSnapshot,
                o.DeliveryAddressSnapshot,
                o.RecipientNameSnapshot,
                o.RecipientPhoneSnapshot
            FROM [ordering].Orders AS o
            WHERE (@FilterByCreator = 0 OR (
                    o.CreatedByUserId = @ActorUserId
                    OR (
                        o.CreatedByUserId IS NULL
                        AND (o.UserId = @ActorUserId OR o.UserId = @SessionActorUserId)
                    )
                  ))
              AND o.CustomerId = @CustomerId
              AND o.StoreId = @StoreId
              AND (@HasStatuses = 0 OR o.Status IN @Statuses)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), o.Id) LIKE N'%' + @Search + N'%'
                    OR o.StoreNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.VendorNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.CustomerNameSnapshot LIKE N'%' + @Search + N'%'
                    OR (
                        N'ORD-' + CONVERT(char(8), o.CreatedAtUtc, 112) + N'-'
                        + UPPER(LEFT(REPLACE(CONVERT(nvarchar(36), o.Id), N'-', N''), 8))
                    ) LIKE N'%' + @Search + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR o.CreatedAtUtc < @CreatedAtUtc
                    OR (
                        o.CreatedAtUtc = @CreatedAtUtc
                        AND o.Id < @Id
                    )
                  )
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC;
            """;

        string[] statusValues = statuses.Value;
        var parameters = new DynamicParameters();
        parameters.Add("ActorUserId", request.ActorUserId);
        parameters.Add("SessionActorUserId", request.SessionActorUserId);
        parameters.Add("CustomerId", request.CustomerId);
        parameters.Add("StoreId", request.StoreId);
        parameters.Add("FilterByCreator", request.FilterByCreator ? 1 : 0);
        parameters.Add("HasStatuses", statusValues.Length > 0 ? 1 : 0);
        parameters.Add("Statuses", statusValues.Length > 0 ? statusValues : EmptyStatuses);
        parameters.Add("Search", search);
        parameters.Add("CreatedAtUtc", cursor?.CreatedAtUtc);
        parameters.Add("Id", cursor?.Id);
        parameters.Add("Take", limit + 1, DbType.Int32);

        List<OrderRow> orders = (await connection.QueryAsync<OrderRow>(
            new CommandDefinition(
                sql,
                parameters,
                cancellationToken: cancellationToken))).AsList();
        IReadOnlyList<OrderStatusCountResponse> statusCounts =
            await ReadStatusCountsAsync(connection, request, search, cancellationToken);

        bool hasNextPage = orders.Count > limit;
        if (orders.Count > limit)
        {
            orders.RemoveRange(limit, orders.Count - limit);
        }

        if (orders.Count == 0)
        {
            return new GetOrdersPageResponse([], null, false, statusCounts);
        }

        Guid[] orderIds = orders.Select(x => x.Id).ToArray();
        const string lineSql =
            """
            SELECT
                l.Id,
                l.OrderId,
                l.ProductId,
                l.VendorProductId,
                l.PriceId,
                l.Quantity,
                l.UnitPriceMinorUnits,
                l.Currency,
                l.PricedAtUtc,
                l.PriceValidFromUtc,
                l.PriceValidUntilUtc,
                l.ProductNameSnapshot,
                l.ProductSkuSnapshot,
                l.UnitSnapshot,
                l.VendorNameSnapshot,
                l.DiscountMinorUnits,
                l.TaxPercent,
                l.TaxMinorUnits
            FROM [ordering].OrderLines AS l
            WHERE l.OrderId IN @OrderIds
            ORDER BY l.Id;
            """;

        List<OrderLineRow> lines =
            (await connection.QueryAsync<OrderLineRow>(
                new CommandDefinition(
                    lineSql,
                    new { OrderIds = orderIds },
                    cancellationToken: cancellationToken))).AsList();
        ILookup<Guid, OrderLineRow> grouped = lines.ToLookup(x => x.OrderId);

        var items = orders.Select(order => OrderResponseFactory.Create(
            order,
            grouped[order.Id].Select(OrderResponseFactory.MapLine).ToArray())).ToList();

        OrderRow last = orders[^1];
        string? nextCursor = hasNextPage
            ? new OrderSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new GetOrdersPageResponse(items, nextCursor, hasNextPage, statusCounts);
    }

    private static async Task<IReadOnlyList<OrderStatusCountResponse>> ReadStatusCountsAsync(
        DbConnection connection,
        GetOrdersQuery request,
        string? search,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                o.Status,
                COUNT(*) AS Total
            FROM [ordering].Orders AS o
            WHERE (@FilterByCreator = 0 OR (
                    o.CreatedByUserId = @ActorUserId
                    OR (
                        o.CreatedByUserId IS NULL
                        AND (o.UserId = @ActorUserId OR o.UserId = @SessionActorUserId)
                    )
                  ))
              AND o.CustomerId = @CustomerId
              AND o.StoreId = @StoreId
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), o.Id) LIKE N'%' + @Search + N'%'
                    OR o.StoreNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.VendorNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.CustomerNameSnapshot LIKE N'%' + @Search + N'%'
                    OR (
                        N'ORD-' + CONVERT(char(8), o.CreatedAtUtc, 112) + N'-'
                        + UPPER(LEFT(REPLACE(CONVERT(nvarchar(36), o.Id), N'-', N''), 8))
                    ) LIKE N'%' + @Search + N'%'
                  )
            GROUP BY o.Status;
            """;

        List<StatusCountRow> rows = (await connection.QueryAsync<StatusCountRow>(
            new CommandDefinition(
                sql,
                new
                {
                    request.ActorUserId,
                    request.SessionActorUserId,
                    request.CustomerId,
                    request.StoreId,
                    FilterByCreator = request.FilterByCreator ? 1 : 0,
                    Search = search
                },
                cancellationToken: cancellationToken))).AsList();

        return rows
            .Select(row => new OrderStatusCountResponse(row.Status, row.Total))
            .ToArray();
    }

    private sealed record StatusCountRow(string Status, int Total);

    private static Result<string[]> ParseStatuses(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) ||
            raw.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return Array.Empty<string>();
        }

        var statuses = new HashSet<string>(StringComparer.Ordinal);
        foreach (string token in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (token.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!OrderStatusParser.TryParse(token, out OrderStatus parsed))
            {
                return Result.Failure<string[]>(OrderErrors.InvalidSearchStatus);
            }

            statuses.Add(parsed.ToString());
            if (parsed == OrderStatus.Pending)
            {
                statuses.Add(OrderStatus.Draft.ToString());
            }
        }

        return statuses.Count == 0
            ? Result.Failure<string[]>(OrderErrors.InvalidSearchStatus)
            : Result.Success<string[]>([.. statuses]);
    }
}
