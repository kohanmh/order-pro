using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;

namespace OrderPro.Modules.Identity.Infrastructure.Identity;

internal sealed class SelectingShahkarVerifier(
    GolrangShahkarClient golrang,
    FinnotechShahkarClient finnotech,
    IRuntimeSettingReader settings) : IShahkarVerifier
{
    public async Task<Result<bool>> VerifyAsync(
        string mobile,
        string nationalCode,
        CancellationToken cancellationToken)
    {
        string provider = await settings.GetAsync(
            InquiryProviderKeys.ShahkarProvider,
            InquiryProviderKeys.Golrang,
            cancellationToken);
        provider = (provider ?? string.Empty).Trim().ToLowerInvariant();

        return provider switch
        {
            InquiryProviderKeys.Golrang or "give" or "giveapi" =>
                await golrang.VerifyAsync(mobile, nationalCode, cancellationToken),
            InquiryProviderKeys.Finnotech =>
                await finnotech.VerifyAsync(mobile, nationalCode, cancellationToken),
            _ => Result.Failure<bool>(ShahkarErrors.UnsupportedProvider)
        };
    }
}
