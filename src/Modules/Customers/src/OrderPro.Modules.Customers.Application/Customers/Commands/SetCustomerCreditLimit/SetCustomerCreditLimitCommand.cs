using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;

public sealed record SetCustomerCreditLimitCommand(
    Guid CustomerId,
    decimal CreditLimit,
    string RowVersion,
    string IdempotencyKey) : ICommand;
