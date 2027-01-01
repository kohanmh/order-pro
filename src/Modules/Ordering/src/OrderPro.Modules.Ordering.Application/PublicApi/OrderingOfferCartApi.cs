using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.PublicApi;

[ModulePublicApi(typeof(IOrderingOfferCartApi))]
internal sealed class OrderingOfferCartApi(ISender sender, IOrderingCartCaller caller) : IOrderingOfferCartApi
{
    public async Task<bool> AddOfferProductsAsync(Guid customerId, Guid storeId, IReadOnlyList<OrderingCartProductLine> lines,
        string idempotencyKey, CancellationToken cancellationToken = default)
    {
        OrderingCartCallerIdentity? identity = await caller.AuthorizeAsync(cancellationToken);
        if (identity is null)
        {
            return false;
        }
        Result<ReorderResultResponse> result = await sender.Send(new AddProductsToCartCommand(identity.ActorUserId, identity.BearerToken,
            customerId, storeId, [.. lines.Select(line => new ProductCartLine(line.ProductId, line.Quantity))],
            idempotencyKey, AllowPartialStockFailures: false, PricingUserId: identity.PricingUserId,
            IsVisitorSession: identity.IsVisitorSession), cancellationToken);
        return result.IsSuccess && result.Value.Added.Count > 0;
    }
}