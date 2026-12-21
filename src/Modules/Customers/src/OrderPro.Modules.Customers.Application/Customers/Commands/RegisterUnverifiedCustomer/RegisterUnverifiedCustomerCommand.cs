namespace OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;

public sealed record RegisterUnverifiedCustomerCommand(Guid EventId, Guid UserId, string FirstName, string LastName)
    : ICommand<Guid>;
