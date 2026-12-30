using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Pricing;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Engagement.Infrastructure.Pricing;

internal sealed class PricingPublicApiClient(IPricingVendorDirectoryApi pricing, IHttpContextAccessor accessor, ILogger<PricingPublicApiClient> logger) : IPricingClient
{
    public async Task<IReadOnlyList<VendorLookupDto>> GetVendorsAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. vendorIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || accessor.HttpContext is not { User.Identity.IsAuthenticated: true } context
            || !context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        try
        {
            Result<IReadOnlyList<PricingVendorBranchName>> result = await pricing.LookupVendorsAsync(ids, cancellationToken);
            return result.IsFailure ? [] : [.. result.Value.Where(row => row.VendorId != Guid.Empty)
                .GroupBy(row => row.VendorId).Select(group => new VendorLookupDto(group.Key, group.First().VendorName ?? string.Empty))];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(exception, "Pricing vendor lookup unavailable.");
            }
            return [];
        }
    }
}
