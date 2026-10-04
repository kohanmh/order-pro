using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Roles.Commands.DeleteRole;

public sealed record DeleteRoleCommand(int Id) : ICommand;
