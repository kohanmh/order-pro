namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public sealed record UserModel(
    Guid UserId,
    string Mobile,
    string Email,
    string Password,
    string FirstName,
    string LastName,
    bool EmailVerified = true,
    bool Enabled = true,
    string? RegistrationUsername = null);

public sealed record ChangePasswordModel(
    string OldPassword,
    string NewPassword);
