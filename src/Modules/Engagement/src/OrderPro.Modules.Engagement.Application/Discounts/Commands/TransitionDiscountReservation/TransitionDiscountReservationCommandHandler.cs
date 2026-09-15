using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;

internal sealed class TransitionDiscountReservationCommandHandler(
    IDiscountRepository discountRepository,
    IDiscountReservationRepository reservationRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<TransitionDiscountReservationCommand, DiscountReservationResponse>
{
    public async Task<Result<DiscountReservationResponse>> Handle(
        TransitionDiscountReservationCommand request,
        CancellationToken cancellationToken)
    {
        IEngagementTransaction? transaction =
            await unitOfWork.BeginSerializableTransactionAsync(cancellationToken);
        try
        {
            DiscountReservation? reservation =
                await reservationRepository.GetByIdAsync(request.ReservationId, cancellationToken);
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
                    await discountRepository.GetManyForUpdateAsync(ids, cancellationToken);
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
}
