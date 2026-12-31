namespace OrderPro.Modules.Identity.PublicApi;

public sealed record IdentityUserLookup(
    Guid Id,
    string FirstName,
    string LastName,
    string Mobile);
