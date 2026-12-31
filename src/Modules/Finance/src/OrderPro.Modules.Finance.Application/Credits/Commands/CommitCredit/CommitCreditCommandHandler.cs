using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Credits.Commands.CommitCredit;

internal sealed class CommitCreditCommandHandler(
    ICreditAccountCommandRepository accounts,
    ICreditReservationCommandRepository reservations,
    ICreditLedgerCommandRepository ledgers,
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
            IdempotencyKey.Create(request.IdempotencyKey).Value,
            CreditOperationType.Committed,
            cancellationToken);
}
