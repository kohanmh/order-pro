namespace OrderPro.Modules.Finance.Application.Credits.Commands.OpenCreditAccount;

public sealed record OpenCreditAccountCommand(
    Guid CustomerId,
    long LimitMinorUnits,
    string IdempotencyKey) : ICommand<CreditOperationResponse>;
