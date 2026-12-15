using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;

namespace OrderPro.Modules.Identity.Infrastructure.Identity;

/// <summary>
/// Postal inquiry currently follows <see cref="InquiryProviderKeys.IdentityInquiryProvider"/>
/// (Finnotech-only). A dedicated key can be added when another provider appears.
/// </summary>
internal sealed class SelectingPostalCodeInquiry(
    FinnotechPostalCodeInquiryClient finnotech,
    IRuntimeSettingReader settings) : IPostalCodeInquiry
{
    public async Task<Result<PostalCodeInquiryResult>> InquireAsync(
        string postalCode,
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
                Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.ProviderDisabled),
            InquiryProviderKeys.Finnotech =>
                await finnotech.InquireAsync(postalCode, cancellationToken),
            _ => Result.Failure<PostalCodeInquiryResult>(PostalCodeInquiryErrors.UnsupportedProvider)
        };
    }
}
