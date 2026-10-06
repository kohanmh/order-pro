using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Commands.AssignProductCategory;

public sealed record AssignUserProductCategoryCommand(Guid UserId, IReadOnlyList<Guid> CategoryIds) : ICommand;
