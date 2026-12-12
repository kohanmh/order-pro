namespace OrderPro.Modules.Finance.Application.Credits.Commands.ReleaseCredit;

public sealed record ReleaseCreditCommand(
    Guid ReservationId,
    string IdempotencyKey) : ICommand<CreditOperationResponse>;
