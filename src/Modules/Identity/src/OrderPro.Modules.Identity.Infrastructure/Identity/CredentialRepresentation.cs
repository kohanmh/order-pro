namespace OrderPro.Modules.Identity.Infrastructure.Identity;

internal sealed record CredentialRepresentation(
    string Type,
    string Value,
    bool Temporary);
