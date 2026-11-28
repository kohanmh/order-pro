using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Credits.Commands.CommitCredit;

public sealed record CommitCreditCommand(Guid ReservationId, string IdempotencyKey) : ICommand<CreditOperationResponse>;

internal sealed class CommitCreditCommandValidator : AbstractValidator<CommitCreditCommand>
{
    public CommitCreditCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class CommitCreditCommandHandler(
    ICreditAccountRepository accounts,
    ICreditReservationRepository reservations,
    ICreditLedgerRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CommitCreditCommand, CreditOperationResponse>
{
    public Task<Result<CreditOperationResponse>> Handle(
        CommitCreditCommand request,
        CancellationToken cancellationToken) =>
        CreditTransition.Handle(
            accounts,
            reservations,
            ledgers,
            clock,
            unitOfWork,
            request.ReservationId,
            request.IdempotencyKey.Trim(),
            CreditOperationType.Committed,
            cancellationToken);
}
