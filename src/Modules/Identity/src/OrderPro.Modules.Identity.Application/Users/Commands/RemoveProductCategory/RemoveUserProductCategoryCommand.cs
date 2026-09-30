using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RemoveProductCategory;

public sealed record RemoveUserProductCategoryCommand(Guid UserId, Guid CategoryId) : ICommand;
