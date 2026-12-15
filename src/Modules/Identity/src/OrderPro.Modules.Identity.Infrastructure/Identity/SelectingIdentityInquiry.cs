using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;

namespace OrderPro.Modules.Identity.Infrastructure.Identity;

internal sealed class SelectingIdentityInquiry(
    FinnotechIdentityInquiryClient finnotech,
    IRuntimeSettingReader settings) : IIdentityInquiry
{
    public async Task<Result<IdentityInquiryResult>> InquireAsync(
        string nationalCode,
        string birthDate,
        CancellationToken cancellationToken)
    {
        string provider = await settings.GetAsync(
            InquiryProviderKeys.IdentityInquiryProvider,
            InquiryProviderKeys.Finnotech,
            cancellationToken);
        provider = (provider ?? string.Empty).Trim().ToLowerInvariant();

        return provider switch
        {
            InquiryProviderKeys.None or "" =>
                Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.ProviderDisabled),
            InquiryProviderKeys.Finnotech =>
                await finnotech.InquireAsync(nationalCode, birthDate, cancellationToken),
            _ => Result.Failure<IdentityInquiryResult>(IdentityInquiryErrors.UnsupportedProvider)
        };
    }
}
