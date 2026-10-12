using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RestoreCustomer;

public sealed record RestoreCustomerCommand(Guid Id) : ICommand;
