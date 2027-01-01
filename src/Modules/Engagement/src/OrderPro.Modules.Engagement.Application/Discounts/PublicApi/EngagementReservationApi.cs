using OrderPro.BuildingBlocks.Application.Composition;
using static OrderPro.Modules.Engagement.Application.Discounts.PublicApi.EngagementQuoteMapping;
using OrderPro.Modules.Engagement.Application.Discounts.Queries;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.PriceCart;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Discounts.PublicApi;

[ModulePublicApi(typeof(IEngagementReservationApi))]
internal sealed class EngagementReservationApi(ISender sender, IDiscountReservationQueryRepository reservations,
    IDateTimeProvider clock, ILogger<EngagementReservationApi> logger) : IEngagementReservationApi
{
    public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
        DateTime olderThanUtc,
        int limit,
        DateTime? afterExpiresAtUtc = null,
        Guid? afterReservationId = null,
        CancellationToken cancellationToken = default) =>
        reservations.ListStaleAsync(olderThanUtc, limit, afterExpiresAtUtc, afterReservationId, cancellationToken);

    public async Task<EngagementReservationCommitResult> ReleaseReservationAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        string releaseKey = $"order:{orderId:N}:discount-release";
        DiscountReservationSnapshot? snapshot = await reservations.GetSnapshotAsync(reservationId, cancellationToken);
        if (snapshot is null || snapshot.OrderId != orderId)
        {
            return new EngagementReservationCommitResult(false, true, "DiscountReservations.OrderMismatch");
        }

        if (snapshot.State == DiscountReservationState.Released)
        {
            return string.Equals(snapshot.TransitionIdempotencyKey, releaseKey, StringComparison.Ordinal)
                ? new EngagementReservationCommitResult(true, false, null)
                : new EngagementReservationCommitResult(false, true, "DiscountReservations.IdempotencyConflict");
        }

        if (snapshot.State != DiscountReservationState.Reserved)
        {
            return new EngagementReservationCommitResult(false, true, "DiscountReservations.NotReleasable");
        }

        Result<DiscountReservationResponse> result = await sender.Send(
            new TransitionDiscountReservationCommand(reservationId, releaseKey, false),
            cancellationToken);
        return result.IsSuccess
            ? new EngagementReservationCommitResult(true, false, null)
            : new EngagementReservationCommitResult(false, false, result.Error.Code);
    }

    public async Task<EngagementReservationCommitResult> CommitReservationAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        string commitKey = $"order:{orderId:N}:discount-commit";
        DiscountReservationSnapshot? snapshot = await reservations.GetSnapshotAsync(reservationId, cancellationToken);
        if (snapshot is null || snapshot.OrderId != orderId)
        {
            return new EngagementReservationCommitResult(false, true, "DiscountReservations.OrderMismatch");
        }

        if (snapshot.State == DiscountReservationState.Committed)
        {
            return string.Equals(snapshot.TransitionIdempotencyKey, commitKey, StringComparison.Ordinal)
                ? new EngagementReservationCommitResult(true, false, null)
                : new EngagementReservationCommitResult(false, true, "DiscountReservations.IdempotencyConflict");
        }

        if (snapshot.State != DiscountReservationState.Reserved || snapshot.ExpiresAtUtc <= clock.UtcNow)
        {
            return new EngagementReservationCommitResult(false, true, "DiscountReservations.NotCommittable");
        }

        Result<DiscountReservationResponse> result =
            await sender.Send(new TransitionDiscountReservationCommand(
                reservationId,
                commitKey,
                true), cancellationToken);

        if (result.IsSuccess)
        {
            return new EngagementReservationCommitResult(true, false, null);
        }

        string code = result.Error.Code;
        bool terminal = code is "DiscountReservations.Terminal"
            or "DiscountReservations.IdempotencyConflict"
            or "DiscountReservations.QuoteSnapshotInvalid"
            or "DiscountReservations.ReservedDiscountMissing";
        return new EngagementReservationCommitResult(false, terminal, code);
    }

    public async Task<bool> IsReservationCommittedAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        string commitKey = $"order:{orderId:N}:discount-commit";
        return await reservations.IsCommittedAsync(reservationId, orderId, commitKey, cancellationToken);
    }

    public async Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        DiscountReservationSnapshot? snapshot = await reservations.GetSnapshotAsync(reservationId, cancellationToken);
        if (snapshot is null)
        {
            return new EngagementReservationRecoveryStatus(EngagementReservationRecoveryState.Missing);
        }

        if (snapshot.OrderId != orderId)
        {
            return new EngagementReservationRecoveryStatus(EngagementReservationRecoveryState.OrderMismatch);
        }

        string commitKey = $"order:{orderId:N}:discount-commit";
        EngagementReservationRecoveryState state = snapshot.State switch
        {
            DiscountReservationState.Committed =>
                string.Equals(snapshot.TransitionIdempotencyKey, commitKey, StringComparison.Ordinal)
                    ? EngagementReservationRecoveryState.Committed
                    : EngagementReservationRecoveryState.IdempotencyConflict,
            DiscountReservationState.Released => EngagementReservationRecoveryState.Released,
            DiscountReservationState.Reserved when snapshot.ExpiresAtUtc <= clock.UtcNow =>
                EngagementReservationRecoveryState.Expired,
            DiscountReservationState.Reserved => EngagementReservationRecoveryState.Reserved,
            _ => EngagementReservationRecoveryState.IdempotencyConflict
        };
        return new EngagementReservationRecoveryStatus(state, snapshot.ExpiresAtUtc);
    }

    public async Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
        Guid orderId,
        Guid customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid paymentMethodId,
        IReadOnlyList<string> couponCodes,
        IReadOnlyList<EngagementCartPriceLine> lines,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<EngagementCartPriceLine> quoteLines = lines ?? [];
        if (orderId == Guid.Empty || customerId == Guid.Empty)
        {
            return EngagementDiscountReservationResult.Failed("Engagement.InvalidReserveRequest");
        }

        string idempotencyKey = $"order:{orderId:N}:discount-reserve";
        Result<DiscountReservationResponse> result = await sender.Send(
            new ReserveDiscountsCommand(
                orderId,
                idempotencyKey,
                new QuoteDiscountsInput(
                    customerId,
                    customerCategoryIds ?? [],
                    storeCategoryIds ?? [],
                    paymentMethodId,
                    couponCodes ?? [],
                    [.. quoteLines.Select(ToQuoteLine)])),
            cancellationToken);

        if (result.IsFailure)
        {
            LogPricingFailure("ReserveDiscounts", result.Error.Code);
            return EngagementDiscountReservationResult.Failed(result.Error.Code);
        }

        DiscountReservationResponse reserved = result.Value;
        return new EngagementDiscountReservationResult(
            true,
            null,
            reserved.ReservationId,
            reserved.OrderId,
            reserved.State,
            reserved.ExpiresAtUtc,
            reserved.Replayed,
            MapQuote(reserved.Quote));
    }

    private void LogPricingFailure(string operation, string errorCode, string? failureReason = null)
    {
        if (logger.IsEnabled(LogLevel.Error))
        {
            logger.LogError(
                "EngagementApi {Operation} failed: {ErrorCode} Reason={FailureReason}",
                operation,
                errorCode,
                failureReason);
        }
    }

}
