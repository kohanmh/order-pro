using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.AssignStoreCategories;

public sealed record AssignStoreCategoriesCommand(
    Guid StoreId,
    IReadOnlyList<Guid> CategoryIds) : ICommand;
