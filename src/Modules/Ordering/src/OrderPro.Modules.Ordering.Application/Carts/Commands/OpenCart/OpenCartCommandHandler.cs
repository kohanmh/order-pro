using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.OpenCart;

internal sealed class OpenCartCommandHandler(
    ICartCommandRepository carts,
    IBusinessIdempotency<OrderingWriteModule> operations,
    ICustomerStoreAccessApi customers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<OpenCartCommand, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(OpenCartCommand request, CancellationToken cancellationToken)
    {
        CustomerDiscountAudienceLookup audience = await customers.GetDiscountAudienceAsync(
            request.ActorUserId,
            request.CustomerId,
            request.StoreId,
            delegated: false,
            cancellationToken);

        if (!audience.Succeeded || audience.Audience is null)
        {
            return Result.Failure<CartResponse>(OrderingErrors.CustomerFactsFailed);
        }

        var fingerprint = new { request.CustomerId, request.StoreId };
        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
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

        if (evaluated.Value.ShouldReplay)
        {
            return await ReplayAsync(evaluated.Value.ResourceId, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteResourceAsync(
            operations, evaluated.Value, unitOfWork,
            async (claim, ct) =>
            {
                Cart? existing = await carts.GetByOwnerScopeAsync(
                    request.ActorUserId,
                    request.CustomerId,
                    request.StoreId,
                    ct);

                DateTime now = dateTimeProvider.UtcNow;
                if (existing is not null)
                {
                    claim(existing.Id);

                    Result savedExisting = await unitOfWork.SaveAsync(
                        CartErrors.ConcurrencyConflict,
                        CartErrors.Conflict,
                        ct);

                    return savedExisting.IsFailure
                        ? Result.Failure<CartResponse>(savedExisting.Error)
                        : await CartResponseFactory.LoadOwnedAsync(
                            carts,
                            request.ActorUserId,
                            existing.Id,
                            true,
                            ct);
                }

                Result<Cart> created = Cart.Create(request.ActorUserId, request.CustomerId, request.StoreId, now);
                if (created.IsFailure)
                {
                    return Result.Failure<CartResponse>(created.Error);
                }

                carts.Add(created.Value);
                claim(created.Value.Id);

                Result saved = await unitOfWork.SaveAsync(
                    CartErrors.ConcurrencyConflict,
                    CartErrors.Conflict,
                    ct);

                return saved.IsFailure
                    ? Result.Failure<CartResponse>(saved.Error)
                    : CartResponseFactory.Create(created.Value, [], false);
            }, ReplayAsync, CartErrors.ConcurrencyConflict, CartErrors.Conflict, cancellationToken);

        Task<Result<CartResponse>> ReplayAsync(Guid replayId, CancellationToken ct) =>
            CartResponseFactory.LoadOwnedAsync(
                carts,
                request.ActorUserId,
                replayId,
                true,
                ct);
    }
}
