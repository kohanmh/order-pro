using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerAccess;

public sealed record GrantCustomerAccessCommand(
    Guid UserId,
    IReadOnlyList<GrantCustomerAccessAssignment> Assignments) : ICommand;

public sealed record GrantCustomerAccessAssignment(
    Guid CustomerId,
    IReadOnlyList<Guid> StoreIds);
