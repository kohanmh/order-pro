using MediatR;
using Dapper;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetPromotionCart;

internal sealed class GetPromotionCartQueryHandler(
    ISender sender,
    IDbConnectionFactory dbConnectionFactory,
    ICatalogRuleClient catalogRules,
    IPricingQuoteClient pricing)
    : IQueryHandler<GetPromotionCartQuery, PromotionCartSnapshot>
{
    public async Task<Result<PromotionCartSnapshot>> Handle(
        GetPromotionCartQuery request,
        CancellationToken cancellationToken)
    {
        Result<CartResponse> cartResult = await sender.Send(
            new GetCartQuery(request.ActorUserId, request.CartId, request.BearerToken),
            cancellationToken);
        if (cartResult.IsFailure)
        {
            return Result.Failure<PromotionCartSnapshot>(cartResult.Error);
        }

        CartResponse cart = cartResult.Value;
        if (cart.CustomerId != request.CustomerId || cart.StoreId != request.StoreId)
        {
            return Result.Failure<PromotionCartSnapshot>(CartErrors.NotFound(request.CartId));
        }

        if (!request.IgnoreCartRowVersion
            && !string.Equals(cart.RowVersion, request.CartRowVersion, StringComparison.Ordinal))
        {
            return Result.Failure<PromotionCartSnapshot>(CartErrors.ConcurrencyConflict);
        }
        if (!cart.PricingComplete && !request.AllowIncompletePricing)
        {
            return Result.Failure<PromotionCartSnapshot>(OrderingErrors.DiscountQuoteFailed);
        }

        (CartVendorBranchResponse Branch, CartItemResponse Item)[] items = cart.VendorBranches
            .SelectMany(branch => branch.Items.Select(item => (Branch: branch, Item: item)))
            .ToArray();
        if (items.Length == 0)
        {
            if (!request.IgnoreCartRowVersion
                && !await VersionMatchesAsync(request, cart.RowVersion, cancellationToken))
            {
                return Result.Failure<PromotionCartSnapshot>(CartErrors.ConcurrencyConflict);
            }
            return new PromotionCartSnapshot(
                cart.Id, cart.RowVersion, cart.CouponCodes, [], [], cart.PricingComplete);
        }

        Guid[] productIds = [.. items.Select(x => x.Item.Product.Id).Distinct()];
        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> facts = await catalogRules.GetManyAsync(
            productIds, cart.CustomerId, cart.StoreId, request.BearerToken, cancellationToken);
        if (facts.IsFailure)
        {
            return Result.Failure<PromotionCartSnapshot>(facts.Error);
        }
        if (productIds.Any(id => !facts.Value.ContainsKey(id)))
        {
            return Result.Failure<PromotionCartSnapshot>(OrderingErrors.CatalogFactsFailed);
        }

        VerifiedQuoteRequest[] quoteRequests =
        [
            .. items.Select(x => new VerifiedQuoteRequest(x.Item.VendorProductId, x.Item.Quantity)).Distinct()
        ];
        Result<IReadOnlyList<VerifiedQuote>> quoteResult = await pricing.ResolveManyAsync(
            cart.CustomerId, request.StoreId, quoteRequests, request.BearerToken, cancellationToken);
        if (quoteResult.IsFailure)
        {
            if (!request.AllowIncompletePricing)
            {
                return Result.Failure<PromotionCartSnapshot>(quoteResult.Error);
            }

            quoteResult = Result.Success<IReadOnlyList<VerifiedQuote>>([]);
        }
        bool completeQuotes = quoteResult.Value.Count == quoteRequests.Length
            && !quoteResult.Value.Where((quote, index) =>
                quote.VendorProductId != quoteRequests[index].VendorProductId).Any();
        if (!completeQuotes
            && !request.AllowIncompletePricing)
        {
            return Result.Failure<PromotionCartSnapshot>(OrderingErrors.PricingQuoteFailed);
        }

        if (!completeQuotes)
        {
            quoteResult = Result.Success<IReadOnlyList<VerifiedQuote>>([]);
        }

        var quotes = quoteRequests.Zip(quoteResult.Value)
            .ToDictionary(pair => pair.First, pair => pair.Second);
        bool pricingComplete = cart.PricingComplete && completeQuotes;
        foreach ((CartVendorBranchResponse branch, CartItemResponse item) in items)
        {
            if (!quotes.TryGetValue(
                    new VerifiedQuoteRequest(item.VendorProductId, item.Quantity),
                    out VerifiedQuote quote))
            {
                continue;
            }

            Result<long> unit = CartPricing.ToMinorUnits(quote.SellPrice, quote.Currency);
            if (unit.IsFailure)
            {
                if (!request.AllowIncompletePricing)
                {
                    return Result.Failure<PromotionCartSnapshot>(unit.Error);
                }

                pricingComplete = false;
                continue;
            }

            bool identityChanged = quote.ProductId != item.Product.Id
                || quote.VendorProductId != item.VendorProductId
                || quote.VendorId != branch.VendorId
                || quote.VendorBranchId != branch.VendorBranchId;
            bool priceChanged = quote.PriceId != item.Price.Id
                || unit.Value != item.UnitPriceMinorUnits
                || !string.Equals(quote.Currency, item.Currency, StringComparison.Ordinal)
                || !request.AllowPriceMetadataDrift
                    && (!catalogFallback(quote, item)
                        || quote.ValidFromUtc != item.PriceValidFromUtc
                        || quote.ValidUntilUtc != item.PriceValidUntilUtc);
            if (identityChanged || priceChanged && !request.AllowPriceMetadataDrift)
            {
                if (!request.AllowPriceMetadataDrift)
                {
                    return Result.Failure<PromotionCartSnapshot>(CartErrors.PriceChanged);
                }

                pricingComplete = false;
            }
        }

        PromotionCartLine[] lines =
        [
            .. items.Select(x =>
            {
                CatalogDiscountFacts fact = facts.Value[x.Item.Product.Id];
                return new PromotionCartLine(
                    x.Item.Id,
                    x.Item.Product.Id,
                    x.Branch.VendorId,
                    x.Branch.VendorBranchId,
                    x.Item.Quantity,
                    TaxInclusivePricing.NetMinorUnits(
                        quotes.TryGetValue(
                            new VerifiedQuoteRequest(x.Item.VendorProductId, x.Item.Quantity),
                            out VerifiedQuote quote)
                            && quote.ProductId == x.Item.Product.Id
                            && quote.VendorProductId == x.Item.VendorProductId
                            && quote.VendorId == x.Branch.VendorId
                            && quote.VendorBranchId == x.Branch.VendorBranchId
                            && CartPricing.ToMinorUnits(quote.SellPrice, quote.Currency).IsSuccess
                            ? CartPricing.ToMinorUnits(quote.SellPrice, quote.Currency).Value
                            : x.Item.UnitPriceMinorUnits,
                        fact.TaxPercent),
                    Math.Max(0, fact.PiecesPerCarton),
                    Math.Max(0, fact.PackSize),
                    fact.CategoryIds);
            })
        ];
        if (!request.IgnoreCartRowVersion
            && !await VersionMatchesAsync(request, cart.RowVersion, cancellationToken))
        {
            return Result.Failure<PromotionCartSnapshot>(CartErrors.ConcurrencyConflict);
        }

        PromotionCartAppliedDiscount[] applied = PromotionCartDiscounts.FromItems(
            [.. items.Select(x => x.Item)]);

        return new PromotionCartSnapshot(
            cart.Id,
            cart.RowVersion,
            cart.CouponCodes,
            lines,
            pricingComplete ? applied : [],
            pricingComplete);
    }

    private static bool catalogFallback(VerifiedQuote quote, CartItemResponse item) =>
        item.Price.Id == Guid.Empty
        && quote.PriceId == Guid.Empty
        && string.Equals(quote.PricingSource, "base_price", StringComparison.OrdinalIgnoreCase);

    private async Task<bool> VersionMatchesAsync(
        GetPromotionCartQuery request,
        string version,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        byte[]? currentVersion = await connection.QuerySingleOrDefaultAsync<byte[]>(
            new CommandDefinition(
                "SELECT RowVersion FROM [ordering].Carts WHERE Id = @CartId AND UserId = @ActorUserId",
                new { request.CartId, request.ActorUserId },
                cancellationToken: cancellationToken));
        return currentVersion is not null
            && string.Equals(Convert.ToBase64String(currentVersion), version, StringComparison.Ordinal);
    }
}
