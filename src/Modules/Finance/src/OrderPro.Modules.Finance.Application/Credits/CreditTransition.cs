using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Credits;

internal static class CreditTransition
{
    public static async Task<Result<CreditOperationResponse>> Handle(
        ICreditAccountRepository accounts,
        ICreditReservationRepository reservations,
        ICreditLedgerRepository ledgers,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        Guid reservationId,
        string key,
        CreditOperationType operation,
        CancellationToken cancellationToken)
    {
        CreditLedger? existing = await ledgers.GetByIdempotencyKeyAsync(key, cancellationToken);
        CreditReservation? reservation = await reservations.GetAsync(reservationId, cancellationToken);
        if (reservation is null)
        {
            return Result.Failure<CreditOperationResponse>(CreditErrors.ReservationNotFound);
        }

        CreditAccount? account = await accounts.GetAsync(reservation.AccountId, cancellationToken);
        if (account is null)
        {
            return Result.Failure<CreditOperationResponse>(CreditErrors.AccountNotFound);
        }

        if (existing is not null)
        {
            return existing.Operation == operation && existing.ReservationId == reservationId
                ? CreditMappings.Operation(account, reservation, operation, true)
                : Result.Failure<CreditOperationResponse>(CreditErrors.IdempotencyConflict);
        }

        Result mutated = operation == CreditOperationType.Committed
            ? account.Commit(reservation.AmountMinorUnits)
            : account.Release(reservation.AmountMinorUnits);
        if (mutated.IsFailure)
        {
            return Result.Failure<CreditOperationResponse>(mutated.Error);
        }

        Result status = operation == CreditOperationType.Committed ? reservation.Commit() : reservation.Release();
        if (status.IsFailure)
        {
            return Result.Failure<CreditOperationResponse>(status.Error);
        }

        Result<CreditLedger> ledger = CreditLedger.Record(
            account.CustomerId,
            reservation.Id,
            reservation.OrderId,
            operation,
            reservation.AmountMinorUnits,
            key,
            clock.UtcNow,
            null);
        if (ledger.IsFailure)
        {
            return Result.Failure<CreditOperationResponse>(ledger.Error);
        }

        ledgers.Insert(ledger.Value);
        Result save = await unitOfWork.SaveAsync(
            CreditErrors.WriteConflict,
            CreditErrors.WriteConflict,
            cancellationToken);
        return save.IsFailure
            ? Result.Failure<CreditOperationResponse>(save.Error)
            : CreditMappings.Operation(account, reservation, operation, false);
    }
}
