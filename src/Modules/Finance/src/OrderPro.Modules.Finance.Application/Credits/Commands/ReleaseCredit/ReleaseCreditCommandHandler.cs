using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Credits.Commands.ReleaseCredit;

internal sealed class ReleaseCreditCommandHandler(
    ICreditAccountCommandRepository accounts,
    ICreditReservationCommandRepository reservations,
    ICreditLedgerCommandRepository ledgers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReleaseCreditCommand, CreditOperationResponse>
{
    public Task<Result<CreditOperationResponse>> Handle(
        ReleaseCreditCommand request,
        CancellationToken cancellationToken) =>
        CreditTransition.Handle(
            accounts,
            reservations,
            ledgers,
            clock,
            unitOfWork,
            request.ReservationId,
            IdempotencyKey.Create(request.IdempotencyKey).Value,
            CreditOperationType.Released,
            cancellationToken);
}
