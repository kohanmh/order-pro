using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.DiscountReservations.DiscountReservationEntries;
using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;

internal sealed class ReserveDiscountsCommandHandler(
    IDiscountRepository discountRepository,
    IDiscountReservationRepository reservationRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ReserveDiscountsCommand, DiscountReservationResponse>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<DiscountReservationResponse>> Handle(
        ReserveDiscountsCommand request,
        CancellationToken cancellationToken)
    {
        QuoteDiscountsInput quoteInput = request.Quote;
        IReadOnlyList<QuoteDiscountLine> lines = quoteInput.Lines ?? [];
        IReadOnlyList<string> coupons = quoteInput.CouponCodes ?? [];
        if (lines.Count is 0 or > 500 || coupons.Count > 20)
        {
            return Result.Failure<DiscountReservationResponse>(DiscountErrors.InvalidQuoteSize);
        }

        string key = request.IdempotencyKey.Trim();
        string fingerprint = Fingerprint(request.OrderId, quoteInput);
        IEngagementTransaction? transaction =
            await unitOfWork.BeginSerializableTransactionAsync(cancellationToken);
        try
        {
            if (!await unitOfWork.TryLockDiscountReservationsAsync(cancellationToken))
            {
                return Result.Failure<DiscountReservationResponse>(DiscountErrors.ConcurrencyConflict);
            }

            DiscountReservation? prior = await reservationRepository.GetByKeyAsync(key, cancellationToken);
            if (prior is not null)
            {
                if (prior.RequestFingerprint != fingerprint)
                {
                    return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.IdempotencyConflict);
                }

                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }

                return ToResponse(prior, true);
            }

            DiscountReservation? existingOrder =
                await reservationRepository.GetByOrderIdAsync(request.OrderId, cancellationToken);
            if (existingOrder is not null)
            {
                return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.OrderAlreadyReserved);
            }

            DateTime now = dateTimeProvider.UtcNow;
            IReadOnlyList<Discount> schemes =
                await discountRepository.GetRunningForUpdateAsync(now, cancellationToken);
            DiscountCandidate[] candidates = schemes
                .Select(CanonicalTargeting.ToCandidate)
                .ToArray();
            DiscountLine[] engineLines = lines
                .Select(x => new DiscountLine(
                    x.ItemId,
                    x.ProductId,
                    x.VendorId,
                    x.Quantity,
                    x.UnitPriceMinorUnits,
                    x.PiecesPerCarton,
                    (x.CategoryIds ?? []).ToHashSet(),
                    x.VendorBranchId))
                .ToArray();
            var audience = new DiscountAudience(
                quoteInput.CustomerId,
                (quoteInput.CustomerCategoryIds ?? []).ToHashSet(),
                (quoteInput.StoreCategoryIds ?? []).ToHashSet(),
                quoteInput.PaymentMethodId,
                coupons);
            Result<DiscountEvaluation> evaluation = DiscountEngine.Evaluate(engineLines, audience, candidates, now);
            if (evaluation.IsFailure)
            {
                return Result.Failure<DiscountReservationResponse>(evaluation.Error);
            }

            var byId = schemes.ToDictionary(x => x.Id);
            foreach (AppliedDiscount applied in evaluation.Value.Applied)
            {
                if (!byId.TryGetValue(applied.DiscountId, out Discount? scheme))
                {
                    return Result.Failure<DiscountReservationResponse>(DiscountReservationErrors.SchemeChanged);
                }

                Result reserved = scheme.Reserve(applied.ReservedQuantity);
                if (reserved.IsFailure)
                {
                    return Result.Failure<DiscountReservationResponse>(reserved.Error);
                }
            }

            DiscountQuoteResponse quote = DiscountQuoteMapper.ToResponse(evaluation.Value);
            string quoteJson = JsonSerializer.Serialize(quote, Json);
            Result<DiscountReservation> created = DiscountReservation.Create(
                request.OrderId,
                quoteInput.CustomerId,
                key,
                fingerprint,
                quoteJson,
                evaluation.Value.SubtotalMinorUnits,
                evaluation.Value.DiscountMinorUnits,
                evaluation.Value.TotalMinorUnits,
                now.AddMinutes(30),
                now);
            if (created.IsFailure)
            {
                return Result.Failure<DiscountReservationResponse>(created.Error);
            }

            DiscountReservation reservation = created.Value;
            reservationRepository.Insert(reservation);
            foreach (AppliedDiscount applied in evaluation.Value.Applied)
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

                reservationRepository.Insert(entry.Value);
            }

            Result saveResult = await unitOfWork.SaveAsync(
                DiscountErrors.ConcurrencyConflict,
                DiscountReservationErrors.OrderAlreadyReserved,
                cancellationToken);
            if (saveResult.IsFailure)
            {
                return Result.Failure<DiscountReservationResponse>(saveResult.Error);
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return ToResponse(reservation, false, quote);
        }
        finally
        {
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
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(canonical, Json))));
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
}
