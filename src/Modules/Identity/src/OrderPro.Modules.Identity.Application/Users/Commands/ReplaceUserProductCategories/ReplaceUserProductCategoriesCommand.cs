using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Commands.ReplaceUserProductCategories;

public sealed record ReplaceUserProductCategoriesCommand(
    Guid UserId,
    IReadOnlyList<Guid> CategoryIds) : ICommand;
