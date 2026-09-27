using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreCategory;

public sealed record RemoveStoreCategoryCommand(
    Guid StoreId,
    Guid CategoryId) : ICommand;
