using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Delete;

public sealed record DeleteStoreCategoryCommand(Guid Id) : ICommand;