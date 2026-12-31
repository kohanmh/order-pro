using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Credits.Commands.AdjustCustomerCredit;

internal sealed class AdjustCustomerCreditCommandHandler(
    ICreditAccountCommandRepository accounts,
    ICreditLedgerCommandRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<AdjustCustomerCreditCommand, CreditOperationResponse>
{
    public async Task<Result<CreditOperationResponse>> Handle(
        AdjustCustomerCreditCommand request,
        CancellationToken cancellationToken)
    {
        string key = IdempotencyKey.Create(request.IdempotencyKey).Value;
        CreditLedger? existing = await ledgers.GetByIdempotencyKeyAsync(key, cancellationToken);
        CreditAccount? account = await accounts.GetByCustomerIdAsync(request.CustomerId, cancellationToken);

        if (existing is not null)
        {
            return existing.Operation == CreditOperationType.Adjusted
                && existing.CustomerId == request.CustomerId
                && existing.BalanceAfterMinorUnits == request.TargetCommittedMinorUnits
                && account is not null
                ? CreditMappings.Operation(account, null, existing.Operation, true)
                : Result.Failure<CreditOperationResponse>(CreditErrors.IdempotencyConflict);
        }

        if (account is null)
        {
            return Result.Failure<CreditOperationResponse>(CreditErrors.AccountNotFound);
        }

        long before = account.CommittedMinorUnits;
        Result adjusted = account.AdjustCommitted(request.TargetCommittedMinorUnits);
        if (adjusted.IsFailure)
        {
            return Result.Failure<CreditOperationResponse>(adjusted.Error);
        }

        Result<CreditLedger> ledger = CreditLedger.Record(
            request.CustomerId,
            null,
            null,
            CreditOperationType.Adjusted,
            Math.Abs(request.TargetCommittedMinorUnits - before),
            key,
            clock.UtcNow,
            request.TargetCommittedMinorUnits);
        if (ledger.IsFailure)
        {
            return Result.Failure<CreditOperationResponse>(ledger.Error);
        }

        ledgers.Add(ledger.Value);
        Result save = await unitOfWork.SaveAsync(
            CreditErrors.WriteConflict,
            CreditErrors.WriteConflict,
            cancellationToken);
        return save.IsFailure
            ? Result.Failure<CreditOperationResponse>(save.Error)
            : CreditMappings.Operation(account, null, ledger.Value.Operation, false);
    }
}
