using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;

public sealed record GrantCustomerMembershipCommand(Guid UserId, Guid CustomerId) : ICommand;
