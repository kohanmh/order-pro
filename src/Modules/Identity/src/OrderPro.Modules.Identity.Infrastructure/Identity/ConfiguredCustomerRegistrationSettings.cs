using Microsoft.Extensions.Options;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;

namespace OrderPro.Modules.Identity.Infrastructure.Identity;

internal sealed class ConfiguredCustomerRegistrationSettings(
    IOptions<CustomerRegistrationOptions> options) : ICustomerRegistrationSettings
{
    public string EmailDomain
    {
        get
        {
            string domain = options.Value.EmailDomain?.Trim() ?? string.Empty;
            return string.IsNullOrWhiteSpace(domain) ? "gpa-customer.com" : domain.TrimStart('@');
        }
    }
}
