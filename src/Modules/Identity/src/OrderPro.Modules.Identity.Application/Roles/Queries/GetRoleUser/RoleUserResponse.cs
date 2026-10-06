namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUser;

public sealed record RoleUserResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string Mobile,
    string Status);
