namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public sealed class CustomerRegistrationOptions
{
    public const string SectionName = "Identity:CustomerRegistration";

    /// <summary>
    /// Domain used to synthesize customer emails as {mobile}@{EmailDomain}.
    /// </summary>
    public string EmailDomain { get; init; } = "gpa-customer.com";
}

public interface ICustomerRegistrationSettings
{
    string EmailDomain { get; }
}
