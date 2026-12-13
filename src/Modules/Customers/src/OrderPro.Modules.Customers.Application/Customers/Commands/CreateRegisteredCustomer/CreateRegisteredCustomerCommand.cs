using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;

public sealed record CreateRegisteredCustomerCommand(
    Guid UserId, string FirstName, string LastName, string Mobile, string NationalCode) : ICommand;
