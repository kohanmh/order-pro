namespace OrderPro.Modules.Identity.Application.Users.Commands.RegisterIdentity;

public sealed record RegisterIdentityCommand(
    Guid UserId,
    string FirstName,
    string LastName,
    string Email,
    string Mobile,
    string Password,
    string ConfirmPassword) : ICommand<Guid>;
