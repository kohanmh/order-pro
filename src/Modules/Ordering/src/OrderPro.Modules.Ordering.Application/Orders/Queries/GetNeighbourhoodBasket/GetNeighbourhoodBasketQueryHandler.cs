using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket;

internal sealed class GetNeighbourhoodBasketQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryApi customers,
    NeighbourhoodBasketOptions options)
    : IQueryHandler<GetNeighbourhoodBasketQuery, NeighbourhoodBasketResponse>
{
    public async Task<Result<NeighbourhoodBasketResponse>> Handle(
        GetNeighbourhoodBasketQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty
            || request.CustomerId == Guid.Empty
            || request.StoreId == Guid.Empty)
        {
            return Result.Failure<NeighbourhoodBasketResponse>(OrderingErrors.ActorRequired);
        }

        NeighbourhoodBasketOptions settings = options;
        int minStores = Math.Max(1, settings.MinimumIndependentStores);
        int windowDays = Math.Clamp(settings.AnalysisWindowDays, 1, 3660);
        int maxCandidates = Math.Clamp(settings.MaximumCandidateStores, 1, 500);
        DateTime sinceUtc = DateTime.UtcNow.AddDays(-windowDays);

        double[] radii =
        [
            Math.Max(0.1, settings.InitialRadiusKilometers),
            Math.Max(0.1, settings.ExpandedRadiusKilometers),
            Math.Max(0.1, settings.MaximumRadiusKilometers)
        ];
        radii = [.. radii.Distinct().OrderBy(static value => value)];

        IReadOnlyList<Guid> nearbyStores = [];
        double appliedRadius = radii[0];
        foreach (double radius in radii)
        {
            nearbyStores = await customers.FindNearbyActiveStoreIdsAsync(
                request.StoreId,
                radius,
                maxCandidates,
                cancellationToken);
            appliedRadius = radius;
            if (nearbyStores.Count >= minStores)
            {
                break;
            }
        }

        if (nearbyStores.Count == 0)
        {
            return new NeighbourhoodBasketResponse(
                0,
                appliedRadius,
                false,
                "insufficient_geo_sample",
                []);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (10000)
                l.ProductId,
                l.Quantity,
                o.CreatedAtUtc,
                o.StoreId
            FROM [ordering].Orders AS o
            INNER JOIN [ordering].OrderLines AS l ON l.OrderId = o.Id
            WHERE o.StoreId IN @StoreIds
              AND o.StoreId <> @StoreId
              AND o.CreatedAtUtc >= @SinceUtc
              AND o.Status NOT IN (0, 8, 9) -- exclude Draft, Cancelled, Rejected
            ORDER BY o.CreatedAtUtc DESC;
            """;

        List<HistoryRow> history = (await connection.QueryAsync<HistoryRow>(
            new CommandDefinition(
                sql,
                new
                {
                    StoreIds = nearbyStores.AsList(),
                    request.StoreId,
                    SinceUtc = sinceUtc
                },
                cancellationToken: cancellationToken))).AsList();

        int independentStores = history.Select(row => row.StoreId).Distinct().Count();
        bool sufficient = independentStores >= minStores;
        if (!sufficient || history.Count == 0)
        {
            return new NeighbourhoodBasketResponse(
                independentStores,
                appliedRadius,
                false,
                "insufficient_geo_sample",
                []);
        }

        // OccasionId = StoreId so SeenIn becomes independent nearby stores per product.
        Result<IReadOnlyList<TypicalBasketLine>> calculated = TypicalBasketCalculator.Calculate(
            history.Select(row => new HistoricalOrderLine(
                row.ProductId,
                row.Quantity,
                Occasion: null,
                OccasionId: row.StoreId)));
        if (calculated.IsFailure)
        {
            return Result.Failure<NeighbourhoodBasketResponse>(calculated.Error);
        }

        TypicalBasketLineResponse[] items =
        [
            .. calculated.Value.Select(row => new TypicalBasketLineResponse(
                row.ProductId,
                row.Quantity,
                row.SeenIn,
                row.OccasionCount))
        ];

        return new NeighbourhoodBasketResponse(
            independentStores,
            appliedRadius,
            true,
            "nearby_stores",
            items);
    }

    private sealed record HistoryRow(Guid ProductId, int Quantity, DateTime CreatedAtUtc, Guid StoreId);
}
