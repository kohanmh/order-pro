using Microsoft.Extensions.Options;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;

namespace OrderPro.Modules.Customers.Infrastructure.Stores;

internal sealed class MyStorePostalInquirySettings(IOptions<MyStorePostalInquiryOptions> options)
    : IMyStorePostalInquirySettings
{
    public TimeSpan InquiryTtl { get; } =
        TimeSpan.FromMinutes(Math.Clamp(options.Value.InquiryTtlMinutes, 1, 24 * 60));
}