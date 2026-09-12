using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Create;

public sealed record CreateStoreCategoryCommand(
    string Name,
    decimal DiscountPercent,
    bool IsDefault,
    int SortOrder = 0) : ICommand<Guid>;