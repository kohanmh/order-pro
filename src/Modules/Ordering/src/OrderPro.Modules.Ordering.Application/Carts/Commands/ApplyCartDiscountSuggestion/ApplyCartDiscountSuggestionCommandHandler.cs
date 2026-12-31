using OrderPro.BuildingBlocks.Application.Idempotency;
using MediatR;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ApplyCartDiscountSuggestion;

internal sealed class ApplyCartDiscountSuggestionCommandHandler(
    ICartCommandRepository carts,
    IBusinessIdempotency<OrderingWriteModule> operations,
    ISender sender) : ICommandHandler<ApplyCartDiscountSuggestionCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(
        ApplyCartDiscountSuggestionCommand request,
        CancellationToken cancellationToken)
    {
        var fingerprint = new
        {
            request.CartId,
            request.SuggestionId,
            request.VendorBranchId,
            request.ExpectedCartRowVersion
        };
        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
            operations,
            request.ActorUserId,
            "apply_discount_suggestion",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<CartResponse>(evaluated.Error);
        }

        var replay = Result.Success<Guid?>(evaluated.Value.ShouldReplay ? evaluated.Value.ResourceId : null);
        if (replay.IsFailure)
        {
            return Result.Failure<CartResponse>(replay.Error);
        }

        if (replay.Value.HasValue)
        {
            return await sender.Send(
                new GetCartQuery(request.ActorUserId, request.CartId, request.BearerToken),
                cancellationToken);
        }

        Cart? cart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
        if (cart is null || cart.StoreId is null)
        {
            return Result.Failure<CartResponse>(CartErrors.NotFound(request.CartId));
        }

        Result version = RowVersionParser.EnsureMatch(cart.RowVersion, request.ExpectedCartRowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<CartResponse>(OrderingErrors.SuggestionCartVersionChanged);
        }

        Result<CartDiscountSuggestionsPageResponse> suggestions = await sender.Send(
            new GetCartDiscountSuggestionsQuery(
                request.ActorUserId,
                request.CartId,
                request.BearerToken,
                VendorBranchId: request.VendorBranchId,
                PricingUserId: request.PricingUserId,
                IsVisitorSession: request.IsVisitorSession),
            cancellationToken);
        if (suggestions.IsFailure)
        {
            return Result.Failure<CartResponse>(suggestions.Error);
        }

        CartDiscountSuggestionResponse? suggestion = suggestions.Value.Suggestions
            .FirstOrDefault(item =>
                item.SuggestionId == request.SuggestionId
                && item.VendorBranchId == request.VendorBranchId);
        if (suggestion is null)
        {
            return Result.Failure<CartResponse>(OrderingErrors.SuggestionExpired);
        }

        if (!string.Equals(suggestion.CartRowVersion, request.ExpectedCartRowVersion, StringComparison.Ordinal))
        {
            return Result.Failure<CartResponse>(OrderingErrors.SuggestionCartVersionChanged);
        }

        ProductCartLine[] lines =
        [
            .. suggestion.Actions
                .Where(action => action.SuggestedQuantity > 0)
                .Select(action => new ProductCartLine(action.ProductId, action.SuggestedQuantity))
        ];
        if (lines.Length == 0)
        {
            return Result.Failure<CartResponse>(OrderingErrors.SuggestionInvalidQuantity);
        }

        Result<ReorderResultResponse> applied = await sender.Send(
            new AddProductsToCartCommand(
                request.ActorUserId,
                request.BearerToken,
                cart.CustomerId,
                cart.StoreId.Value,
                lines,
                request.IdempotencyKey,
                AllowPartialStockFailures: false,
                PricingUserId: request.PricingUserId,
                IsVisitorSession: request.IsVisitorSession,
                RequireAllLines: true,
                ExpectedCartRowVersion: request.ExpectedCartRowVersion,
                IdempotencyOperation: "apply_discount_suggestion",
                SuggestionCartId: request.CartId,
                SuggestionId: request.SuggestionId,
                SuggestionVendorBranchId: request.VendorBranchId),
            cancellationToken);
        if (applied.IsFailure)
        {
            return Result.Failure<CartResponse>(applied.Error);
        }

        return applied.Value.Skipped.Count > 0 || applied.Value.Cart is null
            ? Result.Failure<CartResponse>(OrderingErrors.SuggestionProductUnavailable)
            : applied.Value.Cart;
    }
}
