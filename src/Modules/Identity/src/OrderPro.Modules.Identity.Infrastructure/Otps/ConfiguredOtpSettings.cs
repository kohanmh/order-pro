using Microsoft.Extensions.Options;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;

namespace OrderPro.Modules.Identity.Infrastructure.Otps;

internal sealed class ConfiguredOtpSettings(IOptions<OtpOptions> options) : IOtpSettings
{
    public OtpOptions Current => options.Value;
}
