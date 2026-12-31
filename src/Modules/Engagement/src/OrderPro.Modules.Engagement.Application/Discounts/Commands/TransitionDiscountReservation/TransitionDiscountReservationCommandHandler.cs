using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.DiscountReservations.DiscountReservationEntries;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;

internal sealed class TransitionDiscountReservationCommandHandler(
    IDiscountCommandRepository discountRepository,
    IDiscountReservationCommandRepository reservationRepository,
    IDiscountUsageCommandRepository usageRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<TransitionDiscountReservationCommand, DiscountReservationResponse>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<DiscountReservationResponse>> Handle(
        TransitionDiscountReservationCommand request,
        CancellationToken cancellationToken)
    {
        IEngagementTransaction? transaction =
            await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            DiscountReservation? reservation =
                await reservationRepository.GetByIdAsync(request.ReservationId, cancellationToken);
            if (reservation is null)
            {
                return Result.Failure<DiscountReservationResponse>(
                    DiscountReservationErrors.NotFound(request.ReservationId));
            }

            DiscountResourceLockResult locked = await unitOfWork.TryLockDiscountResourcesAsync(
                DiscountReservationLock.Resources(
                    reservation.OrderId,
                    reservation.Entries.Select(entry => entry.DiscountId)),
                DiscountReservationLock.TimeoutMilliseconds,
                cancellationToken);
            if (!locked.Granted)
            {
                return Result.Failure<DiscountReservationResponse>(MapLockFailure(locked.ResultCode));
            }

            reservationRepository.Detach(reservation);
            reservation = await reservationRepository.GetByIdAsync(request.ReservationId, cancellationToken);
            if (reservation is null)
            {
                return Result.Failure<DiscountReservationResponse>(
                    DiscountReservationErrors.NotFound(request.ReservationId));
            }

            Result<bool> changed = reservation.Transition(
                request.Commit,
                request.IdempotencyKey,
                dateTimeProvider.UtcNow);
            if (changed.IsFailure)
            {
                return Result.Failure<DiscountReservationResponse>(changed.Error);
            }

            if (changed.Value)
            {
                Guid[] ids = reservation.Entries.Select(x => x.DiscountId).ToArray();
                IReadOnlyList<Discount> schemes =
                    await discountRepository.GetManyForReservationAsync(ids, cancellationToken);
                var byId = schemes.ToDictionary(x => x.Id);
                foreach (DiscountReservationEntry entry in reservation.Entries)
                {
                    if (!byId.TryGetValue(entry.DiscountId, out Discount? scheme))
                    {
                        return Result.Failure<DiscountReservationResponse>(
                            DiscountReservationErrors.ReservedDiscountMissing);
                    }

                    Result mutated = request.Commit
                        ? scheme.CommitReservation(entry.ReservedQuantity)
                        : scheme.ReleaseReservation(entry.ReservedQuantity);
                    if (mutated.IsFailure)
                    {
                        return Result.Failure<DiscountReservationResponse>(mutated.Error);
                    }
                }

                if (request.Commit)
                {
                    Result ledger = WriteLedger(reservation, dateTimeProvider.UtcNow);
                    if (ledger.IsFailure)
                    {
                        return Result.Failure<DiscountReservationResponse>(ledger.Error);
                    }
                }

                Result saveResult = await unitOfWork.SaveAsync(
                    DiscountErrors.ConcurrencyConflict,
                    DiscountReservationErrors.IdempotencyConflict,
                    cancellationToken);
                if (saveResult.IsFailure)
                {
                    return Result.Failure<DiscountReservationResponse>(saveResult.Error);
                }
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return ReserveDiscountsCommandHandler.ToResponse(reservation, !changed.Value);
        }
        finally
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    private Result WriteLedger(DiscountReservation reservation, DateTime now)
    {
        if (!reservation.CustomerId.HasValue || reservation.CustomerId.Value == Guid.Empty)
        {
            return Result.Success();
        }

        DiscountQuoteResponse? quote;
        try
        {
            quote = JsonSerializer.Deserialize<DiscountQuoteResponse>(reservation.QuoteJson, Json);
        }
        catch (JsonException)
        {
            return Result.Failure(DiscountReservationErrors.QuoteSnapshotInvalid);
        }

        if (quote is null)
        {
            return Result.Failure(DiscountReservationErrors.QuoteSnapshotInvalid);
        }

        var seen = new HashSet<(Guid ItemId, Guid DiscountId)>();
        foreach (DiscountReservationEntry entry in reservation.Entries)
        {
            if (entry.AmountMinorUnits <= 0)
            {
                continue;
            }

            Result<DiscountUsage> usage = DiscountUsage.RecordDiscount(
                entry.DiscountId,
                reservation.OrderId,
                reservation.CustomerId.Value,
                entry.AmountMinorUnits,
                "Committed discount reservation",
                null,
                now);
            if (usage.IsFailure)
            {
                return usage;
            }

            usageRepository.Add(usage.Value);

            AppliedDiscountResponse? applied = (quote.Applied ?? [])
                .FirstOrDefault(x => x.DiscountId == entry.DiscountId);
            IReadOnlyList<DiscountLineAllocationResponse> allocations =
                applied?.Allocations ?? [];

            foreach (DiscountLineAllocationResponse allocation in allocations)
            {
                if (allocation.AmountMinorUnits <= 0
                    || !seen.Add((allocation.ItemId, entry.DiscountId)))
                {
                    continue;
                }

                Result<OrderItemDiscount> line = OrderItemDiscount.AllocateDiscount(
                    allocation.ItemId,
                    reservation.OrderId,
                    entry.DiscountId,
                    usage.Value.Id,
                    allocation.AmountMinorUnits,
                    now);
                if (line.IsFailure)
                {
                    return line;
                }

                usageRepository.Add(line.Value);
            }
        }

        return Result.Success();
    }

    private static Error MapLockFailure(int resultCode) =>
        resultCode switch
        {
            -1 => DiscountReservationErrors.ReservationTimeout,
            -3 => DiscountErrors.ConcurrencyConflict,
            _ => DiscountReservationErrors.ReservationBusy
        };
}
