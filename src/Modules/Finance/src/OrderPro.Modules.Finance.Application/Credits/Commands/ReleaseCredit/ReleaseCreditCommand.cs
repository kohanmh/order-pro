using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Credits.Commands.ReleaseCredit;

public sealed record ReleaseCreditCommand(Guid ReservationId, string IdempotencyKey) : ICommand<CreditOperationResponse>;

internal sealed class ReleaseCreditCommandValidator : AbstractValidator<ReleaseCreditCommand>
{
    public ReleaseCreditCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class ReleaseCreditCommandHandler(
    ICreditAccountRepository accounts,
    ICreditReservationRepository reservations,
    ICreditLedgerRepository ledgers,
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
            request.IdempotencyKey.Trim(),
            CreditOperationType.Released,
            cancellationToken);
}
