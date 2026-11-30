using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Database;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Engagement.Infrastructure.PublicApi;

internal sealed class EngagementApi(
    ISender sender,
    EngagementDbContext context,
    IDateTimeProvider clock,
    ILogger<EngagementApi> logger) : IEngagementApi
{
    public async Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
        DateTime olderThanUtc,
        int limit,
        DateTime? afterExpiresAtUtc = null,
        Guid? afterReservationId = null,
        CancellationToken cancellationToken = default) =>
        await context.DiscountReservations.AsNoTracking()
            .Where(item => item.State == DiscountReservationState.Reserved
                && item.ExpiresAtUtc < olderThanUtc
                && (afterExpiresAtUtc == null
                    || item.ExpiresAtUtc > afterExpiresAtUtc
                    || item.ExpiresAtUtc == afterExpiresAtUtc && item.Id.CompareTo(afterReservationId!.Value) > 0))
            .OrderBy(item => item.ExpiresAtUtc)
            .ThenBy(item => item.Id)
            .Take(Math.Clamp(limit, 1, 100))
            .Select(item => new EngagementStaleReservation(item.Id, item.OrderId, item.ExpiresAtUtc))
            .ToListAsync(cancellationToken);

    public async Task<EngagementReservationCommitResult> ReleaseReservationAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        string releaseKey = $"order:{orderId:N}:discount-release";
        var snapshot = await context.DiscountReservations.AsNoTracking()
            .Where(item => item.Id == reservationId)
            .Select(item => new { item.OrderId, item.State, item.TransitionIdempotencyKey })
            .SingleOrDefaultAsync(cancellationToken);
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
        var snapshot = await context.DiscountReservations.AsNoTracking()
            .Where(item => item.Id == reservationId)
            .Select(item => new { item.OrderId, item.State, item.ExpiresAtUtc, item.TransitionIdempotencyKey })
            .SingleOrDefaultAsync(cancellationToken);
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
        return await context.DiscountReservations.AsNoTracking()
            .AnyAsync(item => item.Id == reservationId
                && item.OrderId == orderId
                && item.State == DiscountReservationState.Committed
                && item.TransitionIdempotencyKey == commitKey, cancellationToken);
    }

    public async Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
        Guid reservationId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await context.DiscountReservations.AsNoTracking()
            .Where(item => item.Id == reservationId)
            .Select(item => new { item.OrderId, item.State, item.ExpiresAtUtc, item.TransitionIdempotencyKey })
            .SingleOrDefaultAsync(cancellationToken);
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

    public async Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
        IReadOnlyList<EngagementPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId = null,
        CancellationToken cancellationToken = default)
    {
        if (items is null || items.Count == 0)
        {
            return [];
        }

        // Catalog list prices are IRR Rial amounts. Engagement treats unitPriceMinorUnits
        // in that same scale — do not ×100 here.
        Result<IReadOnlyList<ProductPricePreviewItemResponse>> result = await sender.Send(
            new PreviewProductPricesQuery(
                [
                    .. items.Select(item => new PreviewProductPriceItem(
                        item.ProductId,
                        (long)Math.Round(item.UnitPrice, MidpointRounding.AwayFromZero),
                        item.Quantity,
                        item.PiecesPerCarton,
                        item.CategoryIds ?? [],
                        item.VendorId))
                ],
                customerId,
                customerCategoryIds ?? [],
                storeCategoryIds ?? [],
                vendorId),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "EngagementApi PreviewProductPricesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return
        [
            .. result.Value.Select(item => new EngagementPricePreviewResult(
                item.ProductId,
                item.HasDiscount,
                item.FinalPriceMinorUnits,
                item.DiscountPercent,
                item.MaxMarginPercent > 0 ? item.MaxMarginPercent : item.DiscountPercent))
        ];
    }
}
