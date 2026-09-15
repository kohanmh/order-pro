namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public sealed record UserModel(
    string Email,
    string Password,
    string FirstName,
    string LastName);

public sealed record ChangePasswordModel(
    string OldPassword,
    string NewPassword);