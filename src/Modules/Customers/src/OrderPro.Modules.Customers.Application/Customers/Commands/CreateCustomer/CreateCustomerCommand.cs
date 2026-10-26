using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;

public sealed record CreateCustomerCommand(
    Guid ActorUserId,
    string? Code,
    string Name,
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
    decimal CreditLimit = 0,
    IReadOnlyList<Guid>? CategoryIds = null,
    int? OutSourceCompanyID=null,
    bool IsActive = true) : ICommand<Guid>;
