using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.OpenCart;

internal sealed class OpenCartCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    ICustomerRuleClient customerRules,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<OpenCartCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(OpenCartCommand request, CancellationToken cancellationToken)
    {
        Result<CustomerDiscountFacts> audience = await customerRules.GetAsync(
            request.CustomerId,
            request.StoreId,
            request.BearerToken,
            cancellationToken);

        if (audience.IsFailure)
        {
            return Result.Failure<CartResponse>(audience.Error);
        }

        var fingerprint = new { request.CustomerId, request.StoreId };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "open_cart",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (evaluated.IsFailure)
        {
            return Result.Failure<CartResponse>(evaluated.Error);
        }

        Result<Guid?> replay = CartIdempotency.ReplayOrProceed(evaluated.Value);
        if (replay.IsFailure)
        {
            return Result.Failure<CartResponse>(replay.Error);
        }

        if (replay.Value.HasValue)
        {
            return await CartResponseFactory.LoadOwnedAsync(
                carts,
                request.ActorUserId,
                replay.Value.Value,
                true,
                cancellationToken);
        }

        Cart? existing = await carts.GetByOwnerScopeAsync(
            request.ActorUserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);

        DateTime now = dateTimeProvider.UtcNow;
        if (existing is not null)
        {
            Result claimedExisting = CartIdempotency.Claim(
                operations,
                request.ActorUserId,
                "open_cart",
                request.IdempotencyKey,
                fingerprint,
                existing.Id,
                now);

            if (claimedExisting.IsFailure)
            {
                return Result.Failure<CartResponse>(claimedExisting.Error);
            }

            Result savedExisting = await unitOfWork.SaveAsync(
                CartErrors.ConcurrencyConflict,
                CartErrors.Conflict,
                cancellationToken);

            return savedExisting.IsFailure
                ? Result.Failure<CartResponse>(savedExisting.Error)
                : await CartResponseFactory.LoadOwnedAsync(
                    carts,
                    request.ActorUserId,
                    existing.Id,
                    true,
                    cancellationToken);
        }

        Result<Cart> created = Cart.Create(request.ActorUserId, request.CustomerId, request.StoreId, now);
        if (created.IsFailure)
        {
            return Result.Failure<CartResponse>(created.Error);
        }

        carts.Insert(created.Value);
        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "open_cart",
            request.IdempotencyKey,
            fingerprint,
            created.Value.Id,
            now);

        if (claimed.IsFailure)
        {
            return Result.Failure<CartResponse>(claimed.Error);
        }

        Result saved = await unitOfWork.SaveAsync(
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);

        return saved.IsFailure
            ? Result.Failure<CartResponse>(saved.Error)
            : CartResponseFactory.Create(created.Value, [], false);
    }
}
