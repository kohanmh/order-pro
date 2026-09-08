using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;

public sealed record CreateCustomerCommand(
    string Name,
    string FirstName,
    string LastName) : ICommand<Guid>;