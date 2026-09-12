using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Create;

public sealed record CreateCustomerCategoryCommand(
    string Name,
    string Slug,
    string Description,
    string Color,
    int SortOrder = 0) : ICommand<Guid>;