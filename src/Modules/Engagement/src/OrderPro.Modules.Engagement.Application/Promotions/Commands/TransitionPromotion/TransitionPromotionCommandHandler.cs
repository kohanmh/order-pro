using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.PromotionReservations;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Promotions.Commands.ReservePromotion;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.TransitionPromotion;

internal sealed class TransitionPromotionCommandHandler(
    IPromotionCommandRepository promotionRepository,
    IPromotionReservationCommandRepository reservationRepository,
    IDiscountUsageCommandRepository usageRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<TransitionPromotionCommand, PromotionReservationResponse>
{
    public async Task<Result<PromotionReservationResponse>> Handle(
        TransitionPromotionCommand request,
        CancellationToken cancellationToken)
    {
        PromotionReservation? reservation =
            await reservationRepository.GetByIdAsync(request.ReservationId, cancellationToken);
        if (reservation is null)
        {
            return Result.Failure<PromotionReservationResponse>(
                PromotionErrors.ReservationNotFound(request.ReservationId));
        }

        Promotion? promotion = await promotionRepository.GetByIdAsync(reservation.PromotionId, cancellationToken);
        if (promotion is null)
        {
            return Result.Failure<PromotionReservationResponse>(
                PromotionErrors.NotFound(reservation.PromotionId));
        }

        DateTime now = dateTimeProvider.UtcNow;
        if (request.Commit)
        {
            if (reservation.State == ReservationState.Reserved)
            {
                Result committed = promotion.Commit(reservation.Amount);
                if (committed.IsFailure)
                {
                    return Result.Failure<PromotionReservationResponse>(committed.Error);
                }

                if (reservation.OrderId.HasValue && reservation.CustomerId.HasValue)
                {
                    Result<DiscountUsage> usage = DiscountUsage.Record(
                        reservation.PromotionId,
                        reservation.OrderId.Value,
                        reservation.CustomerId.Value,
                        reservation.Amount,
                        "Committed promotion reservation",
                        null,
                        now);
                    if (usage.IsFailure)
                    {
                        return Result.Failure<PromotionReservationResponse>(usage.Error);
                    }

                    usageRepository.Add(usage.Value);
                }
            }

            Result commit = reservation.Commit(now);
            if (commit.IsFailure)
            {
                return Result.Failure<PromotionReservationResponse>(commit.Error);
            }
        }
        else
        {
            if (reservation.State == ReservationState.Reserved)
            {
                Result released = promotion.Release(reservation.Amount);
                if (released.IsFailure)
                {
                    return Result.Failure<PromotionReservationResponse>(released.Error);
                }
            }

            Result release = reservation.Release(now);
            if (release.IsFailure)
            {
                return Result.Failure<PromotionReservationResponse>(release.Error);
            }
        }

        Result saveResult = await unitOfWork.SaveAsync(
            PromotionErrors.ConcurrencyConflict,
            PromotionErrors.CodeAlreadyExists,
            cancellationToken);
        return saveResult.IsFailure
            ? Result.Failure<PromotionReservationResponse>(saveResult.Error)
            : ReservePromotionCommandHandler.ToResponse(reservation);
    }
}
