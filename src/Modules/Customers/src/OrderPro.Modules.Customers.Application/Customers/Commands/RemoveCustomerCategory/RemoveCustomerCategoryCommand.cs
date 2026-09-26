using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RemoveCustomerCategory;

public sealed record RemoveCustomerCategoryCommand(
    Guid CustomerId,
    Guid CategoryId) : ICommand;
