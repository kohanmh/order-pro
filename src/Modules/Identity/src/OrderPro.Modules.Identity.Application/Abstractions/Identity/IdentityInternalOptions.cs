namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public sealed class IdentityInternalOptions
{
    public const string SectionName = "Identity";

    public string InternalApiKey { get; init; } = string.Empty;
}
