namespace OrderPro.Modules.Identity.Infrastructure.Identity;

internal sealed record UserRepresentation(
    string Id,
    string Username,
    string Email,
    string FirstName,
    string LastName,
    bool EmailVerified,
    bool Enabled,
    CredentialRepresentation[] Credentials);
