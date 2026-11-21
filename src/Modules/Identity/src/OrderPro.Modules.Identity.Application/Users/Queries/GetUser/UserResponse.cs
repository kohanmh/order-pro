namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUser;

public sealed record UserResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Mobile,
    string Username,
    string Email,
    string? Position,
    bool EmailVerified,
    bool MobileVerified,
    string Status);
