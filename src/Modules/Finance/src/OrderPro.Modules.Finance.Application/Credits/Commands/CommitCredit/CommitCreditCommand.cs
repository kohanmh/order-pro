namespace OrderPro.Modules.Finance.Application.Credits.Commands.CommitCredit;

public sealed record CommitCreditCommand(
    Guid ReservationId,
    string IdempotencyKey) : ICommand<CreditOperationResponse>;
