using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;

public sealed record UpdateCustomerCommand(
    Guid Id,
    string Code,
    string Name,
    string FirstName,
    string LastName,
    string NationalCode,
    string EconomicCode,
    string RegistrationNumber,
    string Phone,
    string Address,
    string PostalCode,
    decimal CreditLimit) : ICommand;