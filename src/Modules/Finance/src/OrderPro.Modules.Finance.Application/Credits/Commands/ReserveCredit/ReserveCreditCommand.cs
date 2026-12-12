namespace OrderPro.Modules.Finance.Application.Credits.Commands.ReserveCredit;

public sealed record ReserveCreditCommand(
    Guid CustomerId,
    Guid OrderId,
    long AmountMinorUnits,
    string IdempotencyKey) : ICommand<CreditOperationResponse>;
