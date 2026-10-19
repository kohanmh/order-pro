namespace OrderPro.Modules.Identity.Infrastructure.Security;

public sealed class EncryptionOptions
{
    public const string SectionName = "Identity:Encryption";

    public required string Key { get; init; }
}