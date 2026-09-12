using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Update;

public sealed record UpdateCustomerCategoryCommand(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    string Color,
    int SortOrder) : ICommand;