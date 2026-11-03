using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Commands.UpdateUser;

public sealed record UpdateUserCommand(
    Guid UserId,
    string FirstName,
    string LastName,
    string? Username,
    string Email,
    string Mobile,
    string? Position,
    bool IsApprover,
    bool IsAdmin,
    bool IsSuperuser) : ICommand;
