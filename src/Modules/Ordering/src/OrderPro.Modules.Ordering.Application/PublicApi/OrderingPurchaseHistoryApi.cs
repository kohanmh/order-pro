using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.PublicApi;

[ModulePublicApi(typeof(IOrderingPurchaseHistoryApi))]
internal sealed class OrderingPurchaseHistoryApi(ISender sender) : IOrderingPurchaseHistoryApi
{
    public async Task<Result<IReadOnlyList<OrderingTypicalBasketLine>>> GetTypicalBasketAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        int? periodDays,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<TypicalBasketLineResponse>> result = await sender.Send(
            new GetTypicalBasketQuery(actorUserId, customerId, storeId, periodDays),
            cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<IReadOnlyList<OrderingTypicalBasketLine>>(result.Error);
        }

        return result.Value
            .Select(line => new OrderingTypicalBasketLine(
                line.ProductId,
                line.Quantity,
                line.SeenIn,
                line.OccasionCount))
            .ToArray();
    }

    public async Task<Result<OrderingNeighbourhoodBasket>> GetNeighbourhoodBasketAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        Result<NeighbourhoodBasketResponse> result = await sender.Send(
            new GetNeighbourhoodBasketQuery(actorUserId, customerId, storeId),
            cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<OrderingNeighbourhoodBasket>(result.Error);
        }

        NeighbourhoodBasketResponse basket = result.Value;
        return new OrderingNeighbourhoodBasket(
            basket.IndependentStoreCount,
            basket.AppliedRadiusKilometers,
            basket.SampleSufficient,
            basket.Source,
            [
                .. basket.Items.Select(line => new OrderingTypicalBasketLine(
                    line.ProductId,
                    line.Quantity,
                    line.SeenIn,
                    line.OccasionCount))
            ]);
    }
}
