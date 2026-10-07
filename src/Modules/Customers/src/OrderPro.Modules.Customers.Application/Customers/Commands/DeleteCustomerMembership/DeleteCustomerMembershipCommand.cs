using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomerMembership;

public sealed record DeleteCustomerMembershipCommand(Guid Id) : ICommand;
