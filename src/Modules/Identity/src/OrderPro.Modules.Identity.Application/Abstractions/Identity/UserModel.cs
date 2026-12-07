namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public sealed record UserModel(
    Guid UserId,
    string Mobile,
    string Email,
    string Password,
    string FirstName,
    string LastName);

public sealed record ChangePasswordModel(
    string OldPassword,
    string NewPassword);
