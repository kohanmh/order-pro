using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Credits.Commands.OpenCreditAccount;

public sealed record OpenCreditAccountCommand(
    Guid CustomerId,
    long LimitMinorUnits,
    string IdempotencyKey) : ICommand<CreditOperationResponse>;

internal sealed class OpenCreditAccountCommandValidator : AbstractValidator<OpenCreditAccountCommand>
{
    public OpenCreditAccountCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.LimitMinorUnits).GreaterThanOrEqualTo(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class OpenCreditAccountCommandHandler(
    ICreditAccountRepository accounts,
    ICreditLedgerRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<OpenCreditAccountCommand, CreditOperationResponse>
{
    public async Task<Result<CreditOperationResponse>> Handle(
        OpenCreditAccountCommand request,
        CancellationToken cancellationToken)
    {
        string key = request.IdempotencyKey.Trim();
        CreditLedger? existing = await ledgers.GetByIdempotencyKeyAsync(key, cancellationToken);
        CreditAccount? account = await accounts.GetByCustomerIdAsync(request.CustomerId, cancellationToken);

        if (existing is not null)
        {
            return existing.Operation == CreditOperationType.AccountOpened
                && existing.CustomerId == request.CustomerId
                && existing.AmountMinorUnits == request.LimitMinorUnits
                && account is not null
                ? CreditMappings.Operation(account, null, existing.Operation, true)
                : Result.Failure<CreditOperationResponse>(CreditErrors.IdempotencyConflict);
        }

        if (account is not null)
        {
            return Result.Failure<CreditOperationResponse>(CreditErrors.AlreadyExists);
        }

        Result<CreditAccount> opened = CreditAccount.Open(request.CustomerId, request.LimitMinorUnits);
        if (opened.IsFailure)
        {
            return Result.Failure<CreditOperationResponse>(opened.Error);
        }

        account = opened.Value;
        Result<CreditLedger> ledger = CreditLedger.Record(
            account.CustomerId,
            null,
            null,
            CreditOperationType.AccountOpened,
            request.LimitMinorUnits,
            key,
            clock.UtcNow,
            null);
        if (ledger.IsFailure)
        {
            return Result.Failure<CreditOperationResponse>(ledger.Error);
        }

        accounts.Insert(account);
        ledgers.Insert(ledger.Value);
        Result save = await unitOfWork.SaveAsync(
            CreditErrors.WriteConflict,
            CreditErrors.WriteConflict,
            cancellationToken);
        return save.IsFailure
            ? Result.Failure<CreditOperationResponse>(save.Error)
            : CreditMappings.Operation(account, null, ledger.Value.Operation, false);
    }
}
