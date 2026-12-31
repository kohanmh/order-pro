using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.DiscountReservations.DiscountReservationEntries;
using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Diagnostics;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;

internal sealed class ReserveDiscountsCommandHandler(
    IDiscountCommandRepository discountRepository,
    IDiscountReservationCommandRepository reservationRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork,
    IDiscountSchemeQueryRepository schemeQueries,
    ILogger<ReserveDiscountsCommandHandler> logger) : ICommandHandler<ReserveDiscountsCommand, DiscountReservationResponse>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<DiscountReservationResponse>> Handle(
        ReserveDiscountsCommand request,
        CancellationToken cancellationToken)
    {
        var last =
            Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.ReservationBusy);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            last = await HandleOnceAsync(request, attempt, cancellationToken);
            if (last.IsSuccess || !IsTransient(last.Error) || cancellationToken.IsCancellationRequested)
            {
                return last;
            }

            logger.LogWarning(
                "Discount reservation retry: OrderId={OrderId}, Attempt={Attempt}, RetryCount={RetryCount}, FailureCode={FailureCode}, FailureStage={FailureStage}",
                request.OrderId,
                attempt + 1,
                attempt + 1,
                last.Error.Code,
                "retry");
            if (attempt < 2)
            {
                await Task.Delay(25 * (attempt + 1), cancellationToken);
            }
        }

        return last;
    }

    private async Task<Result<DiscountReservationResponse>> HandleOnceAsync(
        ReserveDiscountsCommand request,
        int attempt,
        CancellationToken cancellationToken)
    {
        var total = Stopwatch.StartNew();
        QuoteDiscountsInput quoteInput = request.Quote;
        IReadOnlyList<QuoteDiscountLine> lines = quoteInput.Lines ?? [];
        IReadOnlyList<string> coupons = quoteInput.CouponCodes ?? [];
        if (lines.Count is 0 or > 500 || coupons.Count > 20)
        {
            return Result.Failure<DiscountReservationResponse>(DiscountErrors.InvalidQuoteSize);
        }

        if (!IdempotencyKey.TryCreate(request.IdempotencyKey, out IdempotencyKey? canonical))
        {
            return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.InvalidValue);
        }

        string key = canonical.Value;
        string fingerprint = Fingerprint(request.OrderId, quoteInput);

        DiscountReservation? prior = await reservationRepository.GetByKeyAsync(key, cancellationToken);
        Result<DiscountReservationResponse>? early = TryReplayOrReject(prior, fingerprint);
        if (early is not null)
        {
            return early;
        }

        DiscountReservation? existingOrder =
            await reservationRepository.GetByOrderIdAsync(request.OrderId, cancellationToken);
        if (IsBlockingReservation(existingOrder, prior))
        {
            return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.OrderAlreadyReserved);
        }

        DateTime now = dateTimeProvider.UtcNow;
        DiscountSchemeLoadTelemetry.Begin();
        Result<DiscountEvaluation> prepared = await DiscountQuoteEvaluator.EvaluateAsync(
            schemeQueries,
            now,
            quoteInput,
            logger,
            cancellationToken);
        var loadTelemetry = DiscountSchemeLoadTelemetry.Snapshot();
        if (prepared.IsFailure)
        {
            DiscountSchemeLoadTelemetry.End();
            return Result.Failure<DiscountReservationResponse>(prepared.Error);
        }

        IEngagementTransaction? transaction =
            await unitOfWork.BeginTransactionAsync(cancellationToken);
        var transactionWatch = Stopwatch.StartNew();
        try
        {
            Guid[] preparedDiscountIds =
            [
                .. prepared.Value.Applied.Select(applied => applied.DiscountId)
            ];
            DiscountResourceLockResult locked = await unitOfWork.TryLockDiscountResourcesAsync(
                DiscountReservationLock.Resources(request.OrderId, preparedDiscountIds),
                DiscountReservationLock.TimeoutMilliseconds,
                cancellationToken);
            if (!locked.Granted)
            {
                logger.LogWarning(
                    "Discount reservation lock failed: OrderId={OrderId}, ResourceType={ResourceType}, LockResult={LockResult}, LockResultCode={LockResultCode}, LockWaitMs={LockWaitMs}, CandidateCount={CandidateCount}, RetryCount={RetryCount}, FailureCode={FailureCode}, FailureStage={FailureStage}",
                    request.OrderId,
                    locked.ResourceType,
                    locked.Outcome,
                    locked.ResultCode,
                    locked.WaitMilliseconds,
                    loadTelemetry.CandidateDiscountCount,
                    attempt,
                    MapLockFailure(locked).Code,
                    "lock");
                return Result.Failure<DiscountReservationResponse>(MapLockFailure(locked));
            }

            prior = await reservationRepository.GetByKeyAsync(key, cancellationToken);
            early = TryReplayOrReject(prior, fingerprint);
            if (early is not null)
            {
                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }

                return early;
            }

            existingOrder = await reservationRepository.GetByOrderIdAsync(request.OrderId, cancellationToken);
            if (IsBlockingReservation(existingOrder, prior))
            {
                return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.OrderAlreadyReserved);
            }

            DateTime revalidatedAt = dateTimeProvider.UtcNow;
            Result<DiscountEvaluation> revalidated = await DiscountQuoteEvaluator.EvaluateAsync(
                schemeQueries,
                revalidatedAt,
                quoteInput,
                logger,
                cancellationToken);
            if (revalidated.IsFailure)
            {
                return Result.Failure<DiscountReservationResponse>(revalidated.Error);
            }

            if (!SameFinancialQuote(prepared.Value, revalidated.Value))
            {
                logger.LogWarning(
                    "Discount reservation quote changed before persist: OrderId={OrderId}, PreparedDiscountCount={PreparedDiscountCount}, CurrentDiscountCount={CurrentDiscountCount}, RetryCount={RetryCount}, FailureCode={FailureCode}, FailureStage={FailureStage}",
                    request.OrderId,
                    prepared.Value.Applied.Count,
                    revalidated.Value.Applied.Count,
                    attempt,
                    DiscountReservationErrors.SchemeChanged.Code,
                    "revalidate");
                return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.SchemeChanged);
            }

            Guid[] appliedIds = [.. revalidated.Value.Applied.Select(applied => applied.DiscountId)];
            IReadOnlyList<Discount> schemes =
                await discountRepository.GetManyForReservationAsync(appliedIds, cancellationToken);
            var byId = schemes.ToDictionary(x => x.Id);
            foreach (AppliedDiscount applied in revalidated.Value.Applied)
            {
                if (!byId.TryGetValue(applied.DiscountId, out Discount? scheme) || !scheme.IsRunning(revalidatedAt))
                {
                    return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.SchemeChanged);
                }

                Result reserved = scheme.Reserve(applied.ReservedQuantity);
                if (reserved.IsFailure)
                {
                    return Result.Failure<DiscountReservationResponse>(reserved.Error);
                }
            }

            DiscountQuoteResponse quote = DiscountQuoteMapper.ToResponse(revalidated.Value);
            string quoteJson = JsonSerializer.Serialize(quote, Json);
            DiscountReservation reservation;
            if (prior is { State: DiscountReservationState.Released })
            {
                if (!EntriesMatch(prior, revalidated.Value.Applied))
                {
                    return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.SchemeChanged);
                }

                Result reactivated = prior.Reactivate(
                    fingerprint,
                    quoteJson,
                    revalidated.Value.SubtotalMinorUnits,
                    revalidated.Value.DiscountMinorUnits,
                    revalidated.Value.TotalMinorUnits,
                    now.AddMinutes(30),
                    now);
                if (reactivated.IsFailure)
                {
                    return Result.Failure<DiscountReservationResponse>(reactivated.Error);
                }

                reservation = prior;
            }
            else
            {
                Result<DiscountReservation> created = DiscountReservation.Create(
                    request.OrderId,
                    quoteInput.CustomerId,
                    key,
                    fingerprint,
                    quoteJson,
                    revalidated.Value.SubtotalMinorUnits,
                    revalidated.Value.DiscountMinorUnits,
                    revalidated.Value.TotalMinorUnits,
                    now.AddMinutes(30),
                    now);
                if (created.IsFailure)
                {
                    return Result.Failure<DiscountReservationResponse>(created.Error);
                }

                reservation = created.Value;
                reservationRepository.Add(reservation);
                foreach (AppliedDiscount applied in revalidated.Value.Applied)
                {
                    Result<DiscountReservationEntry> entry = DiscountReservationEntry.Create(
                        reservation.Id,
                        applied.DiscountId,
                        applied.AmountMinorUnits,
                        applied.ReservedQuantity);
                    if (entry.IsFailure)
                    {
                        return Result.Failure<DiscountReservationResponse>(entry.Error);
                    }

                    reservationRepository.Add(entry.Value);
                }
            }

            Result saveResult = await unitOfWork.SaveAsync(
                DiscountErrors.ConcurrencyConflict,
                DiscountReservationErrors.OrderAlreadyReserved,
                cancellationToken);
            if (saveResult.IsFailure)
            {
                logger.LogWarning(
                    "Discount reservation save failed: OrderId={OrderId}, FailureCode={FailureCode}, FailureStage={FailureStage}, RetryCount={RetryCount}",
                    request.OrderId,
                    saveResult.Error.Code,
                    "persist",
                    attempt);
                return Result.Failure<DiscountReservationResponse>(saveResult.Error);
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            transactionWatch.Stop();
            total.Stop();
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Discount reservation completed: OrderId={OrderId}, ReservationId={ReservationId}, ReservationState={ReservationState}, CandidateCount={CandidateCount}, SelectedDiscountCount={SelectedDiscountCount}, SelectedTierCount={SelectedTierCount}, LoadedDiscountCount={LoadedDiscountCount}, LoadedTierCount={LoadedTierCount}, LoadedTargetCount={LoadedTargetCount}, LockResourceType={LockResourceType}, LockWaitMs={LockWaitMs}, LockHoldMs={LockHoldMs}, LockResult={LockResult}, LockResultCode={LockResultCode}, TransactionMs={TransactionMs}, TotalMs={TotalMs}, SqlCommandCount={SqlCommandCount}, RetryCount={RetryCount}, FailureStage={FailureStage}",
                    request.OrderId,
                    reservation.Id,
                    reservation.State,
                    loadTelemetry.CandidateDiscountCount,
                    revalidated.Value.Applied.Count,
                    revalidated.Value.VolumeRewards.Count,
                    loadTelemetry.LoadedDiscountCount,
                    loadTelemetry.LoadedTierCount,
                    loadTelemetry.LoadedTargetCount,
                    locked.ResourceType,
                    locked.WaitMilliseconds,
                    transactionWatch.ElapsedMilliseconds,
                    locked.Outcome,
                    locked.ResultCode,
                    transactionWatch.ElapsedMilliseconds,
                    total.ElapsedMilliseconds,
                    loadTelemetry.SqlCommandCount,
                    attempt,
                    "none");
            }

            return ToResponse(reservation, false, quote);
        }
        finally
        {
            DiscountSchemeLoadTelemetry.End();
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    internal static string Fingerprint(Guid orderId, QuoteDiscountsInput request)
    {
        var canonical = new
        {
            OrderId = orderId,
            request.CustomerId,
            CustomerCategoryIds = (request.CustomerCategoryIds ?? []).Where(x => x != Guid.Empty).Distinct().OrderBy(x => x).ToArray(),
            StoreCategoryIds = (request.StoreCategoryIds ?? []).Where(x => x != Guid.Empty).Distinct().OrderBy(x => x).ToArray(),
            request.PaymentMethodId,
            CouponCodes = (request.CouponCodes ?? [])
                .Select(x => (x ?? string.Empty).Trim().ToUpperInvariant())
                .Where(x => x.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToArray(),
            Lines = (request.Lines ?? [])
                .OrderBy(x => x.ItemId)
                .Select(x => new
                {
                    x.ItemId,
                    x.ProductId,
                    x.VendorId,
                    x.Quantity,
                    x.UnitPriceMinorUnits,
                    x.PiecesPerCarton,
                    CategoryIds = (x.CategoryIds ?? []).Where(id => id != Guid.Empty).Distinct().OrderBy(id => id).ToArray()
                })
                .ToArray()
        };
        return EngagementLedgerFingerprint.HistoricalPayload(JsonSerializer.Serialize(canonical, Json));
    }

    internal static Result<DiscountReservationResponse> ToResponse(
        DiscountReservation reservation,
        bool replayed,
        DiscountQuoteResponse? quote = null)
    {
        DiscountQuoteResponse snapshot = quote
            ?? JsonSerializer.Deserialize<DiscountQuoteResponse>(reservation.QuoteJson, Json);
        if (snapshot is null)
        {
            return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.QuoteSnapshotInvalid);
        }

        return new DiscountReservationResponse(
            reservation.Id,
            reservation.OrderId,
            reservation.State.ToString(),
            reservation.ExpiresAtUtc,
            replayed,
            snapshot);
    }

    private static Result<DiscountReservationResponse>? TryReplayOrReject(
        DiscountReservation? prior,
        string fingerprint)
    {
        if (prior is null)
        {
            return null;
        }

        if (prior.RequestFingerprint != fingerprint)
        {
            return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.IdempotencyConflict);
        }

        return prior.State == DiscountReservationState.Released
            ? null
            : ToResponse(prior, true);
    }

    private static bool IsBlockingReservation(DiscountReservation? existingOrder, DiscountReservation? prior) =>
        existingOrder is not null
        && existingOrder.State != DiscountReservationState.Released
        && (prior is null || existingOrder.Id != prior.Id);

    private static bool EntriesMatch(
        DiscountReservation reservation,
        IReadOnlyList<AppliedDiscount> applied)
    {
        if (reservation.Entries.Count != applied.Count)
        {
            return false;
        }

        var byDiscount = reservation.Entries.ToDictionary(entry => entry.DiscountId);
        foreach (AppliedDiscount item in applied)
        {
            if (!byDiscount.TryGetValue(item.DiscountId, out DiscountReservationEntry? entry)
                || entry.AmountMinorUnits != item.AmountMinorUnits
                || entry.ReservedQuantity != item.ReservedQuantity)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsTransient(Error error) =>
        error.Code is "Discounts.ConcurrencyConflict"
            or "Discounts.ReservationBusy"
            or "Discounts.ReservationTimeout";

    private static Error MapLockFailure(DiscountResourceLockResult locked) =>
        locked.ResultCode switch
        {
            -1 => DiscountReservationErrors.ReservationTimeout,
            -3 => DiscountErrors.ConcurrencyConflict,
            _ => DiscountReservationErrors.ReservationBusy
        };

    private static bool SameFinancialQuote(DiscountEvaluation prepared, DiscountEvaluation current)
    {
        if (prepared.SubtotalMinorUnits != current.SubtotalMinorUnits
            || prepared.DiscountMinorUnits != current.DiscountMinorUnits
            || prepared.TotalMinorUnits != current.TotalMinorUnits
            || prepared.Applied.Count != current.Applied.Count
            || prepared.VolumeRewards.Count != current.VolumeRewards.Count)
        {
            return false;
        }

        var currentApplied = current.Applied.ToDictionary(applied => applied.DiscountId);
        foreach (AppliedDiscount left in prepared.Applied)
        {
            if (!currentApplied.TryGetValue(left.DiscountId, out AppliedDiscount? right)
                || left.AmountMinorUnits != right.AmountMinorUnits
                || left.ReservedQuantity != right.ReservedQuantity
                || left.AppliedTierPercent != right.AppliedTierPercent
                || left.AppliedTierFixedAmountMinorUnits != right.AppliedTierFixedAmountMinorUnits
                || left.Allocations.Count != right.Allocations.Count)
            {
                return false;
            }

            for (int allocation = 0; allocation < left.Allocations.Count; allocation++)
            {
                if (left.Allocations[allocation] != right.Allocations[allocation])
                {
                    return false;
                }
            }
        }

        var currentRewards =
            current.VolumeRewards.ToDictionary(reward => reward.DiscountId);
        foreach (VolumeRewardDecision left in prepared.VolumeRewards)
        {
            if (!currentRewards.TryGetValue(left.DiscountId, out VolumeRewardDecision? right)
                || left.TierId != right.TierId
                || left.RewardKind != right.RewardKind)
            {
                return false;
            }
        }

        return true;
    }
}
