using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.PromotionReservations;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.ReservePromotion;

internal sealed class ReservePromotionCommandHandler(
    IPromotionCommandRepository promotionRepository,
    IPromotionReservationCommandRepository reservationRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ReservePromotionCommand, PromotionReservationResponse>
{
    public async Task<Result<PromotionReservationResponse>> Handle(
        ReservePromotionCommand request,
        CancellationToken cancellationToken)
    {
        if (request.Subtotal < 0)
        {
            return Result.Failure<PromotionReservationResponse>(PromotionErrors.InvalidConfiguration);
        }

        if (request.OrderId.HasValue != request.CustomerId.HasValue)
        {
            return Result.Failure<PromotionReservationResponse>(PromotionErrors.AttributionMismatch);
        }

        if (!IdempotencyKey.TryCreate(request.IdempotencyKey, out IdempotencyKey? canonical))
        {
            return Result.Failure<PromotionReservationResponse>(PromotionErrors.IdempotencyRequired);
        }

        string key = canonical.Value;
        string fingerprint = Fingerprint(request.Code, request.Subtotal, request.OrderId, request.CustomerId);
        PromotionReservation? prior = await reservationRepository.GetByKeyAsync(key, cancellationToken);
        if (prior is not null)
        {
            return prior.RequestFingerprint == fingerprint
                ? ToResponse(prior)
                : Result.Failure<PromotionReservationResponse>(EngagementErrors.IdempotencyConflict);
        }

        Promotion? promotion = await promotionRepository.GetByCodeAsync(
            request.Code.Trim().ToUpperInvariant(),
            cancellationToken);
        if (promotion is null)
        {
            return Result.Failure<PromotionReservationResponse>(PromotionErrors.CodeNotFound);
        }

        DateTime now = dateTimeProvider.UtcNow;
        decimal amount = promotion.Quote(request.Subtotal, now);
        if (amount <= 0 || !promotion.HasCapacity(amount))
        {
            return Result.Failure<PromotionReservationResponse>(PromotionErrors.NotEligible);
        }

        Result reserved = promotion.Reserve(amount);
        if (reserved.IsFailure)
        {
            return Result.Failure<PromotionReservationResponse>(reserved.Error);
        }

        Result<PromotionReservation> created = PromotionReservation.Create(
            promotion.Id,
            key,
            fingerprint,
            amount,
            now,
            request.OrderId,
            request.CustomerId);
        if (created.IsFailure)
        {
            return Result.Failure<PromotionReservationResponse>(created.Error);
        }

        reservationRepository.Add(created.Value);
        Result saveResult = await unitOfWork.SaveAsync(
            PromotionErrors.ConcurrencyConflict,
            EngagementErrors.IdempotencyConflict,
            cancellationToken);
        return saveResult.IsFailure
            ? Result.Failure<PromotionReservationResponse>(saveResult.Error)
            : ToResponse(created.Value);
    }

    internal static string Fingerprint(string code, decimal subtotal, Guid? orderId, Guid? customerId) =>
        EngagementLedgerFingerprint.HistoricalPayload($"{code.Trim().ToUpperInvariant()}|{subtotal:F2}|{orderId:D}|{customerId:D}");

    internal static PromotionReservationResponse ToResponse(PromotionReservation reservation) =>
        new(reservation.Id, reservation.PromotionId, reservation.Amount, reservation.State.ToString());
}
