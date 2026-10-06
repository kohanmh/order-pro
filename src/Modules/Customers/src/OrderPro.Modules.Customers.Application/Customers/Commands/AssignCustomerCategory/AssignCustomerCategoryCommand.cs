using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.AssignCustomerCategory;

public sealed record AssignCustomerCategoryCommand(
    Guid CustomerId,
    IReadOnlyList<Guid> CategoryIds) : ICommand;
