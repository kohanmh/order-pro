namespace OrderPro.Modules.Finance.Application.Credits.Commands.AdjustCustomerCredit;

public sealed record AdjustCustomerCreditCommand(
    Guid CustomerId,
    long TargetCommittedMinorUnits,
    string Description,
    string IdempotencyKey) : ICommand<CreditOperationResponse>;
