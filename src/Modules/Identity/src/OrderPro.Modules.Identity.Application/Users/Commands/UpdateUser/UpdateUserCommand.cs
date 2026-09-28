using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Commands.UpdateUser;

public sealed record UpdateUserCommand(
    Guid UserId,
    string FirstName,
    string LastName,
    string? Username,
    string Email,
    string Mobile,
    string? Position,
    bool EmailVerified,
    bool MobileVerified,
    UserStatus Status,
    bool IsApprover,
    bool IsAdmin,
    bool IsSuperuser) : ICommand;
