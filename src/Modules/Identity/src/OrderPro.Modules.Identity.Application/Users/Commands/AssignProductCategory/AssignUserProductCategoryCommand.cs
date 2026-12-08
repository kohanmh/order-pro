namespace OrderPro.Modules.Identity.Application.Users.Commands.AssignProductCategory;

public sealed record AssignUserProductCategoryCommand(
    Guid UserId,
    IReadOnlyList<Guid> CategoryIds) : ICommand;