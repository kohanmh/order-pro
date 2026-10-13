namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUsers;

public sealed record UserItemResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string Mobile,
    string Status,
    DateTime CreatedAt,
    bool IsSuperuser,
    bool IsAdmin,
    bool IsApprover);
