using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Credits.Commands.ReserveCredit;

public sealed record ReserveCreditCommand(
    Guid CustomerId,
    Guid OrderId,
    long AmountMinorUnits,
    string IdempotencyKey) : ICommand<CreditOperationResponse>;

internal sealed class ReserveCreditCommandValidator : AbstractValidator<ReserveCreditCommand>
{
    public ReserveCreditCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class ReserveCreditCommandHandler(
    ICreditAccountRepository accounts,
    ICreditReservationRepository reservations,
    ICreditLedgerRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReserveCreditCommand, CreditOperationResponse>
{
    public async Task<Result<CreditOperationResponse>> Handle(
        ReserveCreditCommand request,
        CancellationToken cancellationToken)
    {
        string key = request.IdempotencyKey.Trim();
        CreditLedger? existing = await ledgers.GetByIdempotencyKeyAsync(key, cancellationToken);
        CreditAccount? account = await accounts.GetByCustomerIdAsync(request.CustomerId, cancellationToken);

        if (existing is not null)
        {
            if (existing.Operation != CreditOperationType.Reserved
                || existing.CustomerId != request.CustomerId
                || existing.OrderId != request.OrderId
                || existing.AmountMinorUnits != request.AmountMinorUnits
                || account is null
                || existing.ReservationId is null)
            {
                return Result.Failure<CreditOperationResponse>(CreditErrors.IdempotencyConflict);
            }

            CreditReservation? replay = await reservations.GetAsync(existing.ReservationId.Value, cancellationToken);
            return replay is null
                ? Result.Failure<CreditOperationResponse>(CreditErrors.IdempotencyConflict)
                : CreditMappings.Operation(account, replay, existing.Operation, true);
        }

        if (account is null)
        {
            return Result.Failure<CreditOperationResponse>(CreditErrors.AccountNotFound);
        }

        Result reserved = account.Reserve(request.AmountMinorUnits);
        if (reserved.IsFailure)
        {
            return Result.Failure<CreditOperationResponse>(reserved.Error);
        }

        Result<CreditReservation> reservation = CreditReservation.Create(account.Id, request.OrderId, request.AmountMinorUnits);
        if (reservation.IsFailure)
        {
            return Result.Failure<CreditOperationResponse>(reservation.Error);
        }

        Result<CreditLedger> ledger = CreditLedger.Record(
            account.CustomerId,
            reservation.Value.Id,
            request.OrderId,
            CreditOperationType.Reserved,
            request.AmountMinorUnits,
            key,
            clock.UtcNow,
            null);
        if (ledger.IsFailure)
        {
            return Result.Failure<CreditOperationResponse>(ledger.Error);
        }

        reservations.Insert(reservation.Value);
        ledgers.Insert(ledger.Value);
        Result save = await unitOfWork.SaveAsync(
            CreditErrors.WriteConflict,
            CreditErrors.WriteConflict,
            cancellationToken);
        return save.IsFailure
            ? Result.Failure<CreditOperationResponse>(save.Error)
            : CreditMappings.Operation(account, reservation.Value, ledger.Value.Operation, false);
    }
}
