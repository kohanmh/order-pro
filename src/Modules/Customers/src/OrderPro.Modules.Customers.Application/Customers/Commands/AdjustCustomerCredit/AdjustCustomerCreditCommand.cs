using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;

public sealed record AdjustCustomerCreditCommand(
    Guid ActorUserId,
    Guid CustomerId,
    decimal TargetBalance,
    string Description,
    string IdempotencyKey) : ICommand;
