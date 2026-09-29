namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUser;

public sealed record UserResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Mobile,
    string Email,
    string? Position,
    bool IsApprover,
    bool IsAdmin,
    bool IsSuperuser);
