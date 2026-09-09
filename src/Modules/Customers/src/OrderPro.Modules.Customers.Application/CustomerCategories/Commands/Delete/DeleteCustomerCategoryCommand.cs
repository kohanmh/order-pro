using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Delete;

public sealed record DeleteCustomerCategoryCommand(Guid Id) : ICommand;