namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public sealed class CustomerRegistrationOptions
{
    public const string SectionName = "Identity:CustomerRegistration";

    public const string AliveDeathStatus = "زنده";

    /// <summary>
    /// Domain used to synthesize customer emails as {mobile}@{EmailDomain}.
    /// </summary>
    public string EmailDomain { get; init; } = "gpa-customer.com";

    /// <summary>
    /// How long a successful inquiry verificationId remains usable for start.
    /// </summary>
    public int InquiryTtlMinutes { get; init; } = 30;
}

public interface ICustomerRegistrationSettings
{
    string EmailDomain { get; }

    TimeSpan InquiryTtl { get; }

    string AliveDeathStatusValue { get; }
}

public static class CustomerRegistrationEmail
{
    public static string Build(string normalizedMobile, string emailDomain)
    {
        string domain = string.IsNullOrWhiteSpace(emailDomain)
            ? "gpa-customer.com"
            : emailDomain.Trim().TrimStart('@');
        return $"{normalizedMobile}@{domain}";
    }
}
