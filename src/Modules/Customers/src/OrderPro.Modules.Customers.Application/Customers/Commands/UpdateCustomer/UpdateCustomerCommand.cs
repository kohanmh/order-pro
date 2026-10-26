using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;

public sealed record UpdateCustomerCommand(
    Guid Id,
    string Name,
    bool IsActive,
    string RowVersion,
    string IdempotencyKey,
    string OutSourceID,
    string OutSourceStatusID,
    string? FirstName = null,
    string? LastName = null,
    string? NationalCode = null,
    string? EconomicCode = null,
    string? RegistrationNumber = null,
    string? Phone = null,
    string? Address = null,
    string? PostalCode = null,
    string? Code = null,
    int? OutSourceCompanyID=null) : ICommand;
