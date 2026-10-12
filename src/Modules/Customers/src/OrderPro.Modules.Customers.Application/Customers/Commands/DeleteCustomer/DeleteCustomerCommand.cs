using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomer;

public sealed record DeleteCustomerCommand(
    Guid Id,
    Guid? ActorUserId = null,
    string? Reason = null) : ICommand;
