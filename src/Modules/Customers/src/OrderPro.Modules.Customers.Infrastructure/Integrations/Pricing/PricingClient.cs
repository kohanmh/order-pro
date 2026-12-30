using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Infrastructure.Integrations.Pricing;

internal sealed class PricingClient(IPricingVendorDirectoryApi pricing, IHttpContextAccessor context) : IPricingClient
{
    public async Task<IReadOnlyList<VendorResponse>> GetVendorsAsync(
        IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<PricingVendorBranchName>> result = await pricing.LookupVendorsAsync(vendorIds, cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Error.Code);
        }

        return [.. result.Value.Select(row => new VendorResponse(row.VendorId, row.VendorName, row.BranchId, row.BranchName))];
    }

    public async Task<IReadOnlyList<VendorBranchLookup>> GetVendorBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. vendorBranchIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || context.HttpContext?.User.Identity?.IsAuthenticated != true)
        {
            return [];
        }

        try
        {
            IReadOnlyList<PricingVendorBranchLookup> branches = await pricing.LookupVendorBranchesAsync(ids, cancellationToken);
            return [.. branches.Select(row => new VendorBranchLookup(row.Id, row.Name, row.Code, row.VendorId, row.VendorName))];
        }
        catch (Exception exception) when (exception is System.Data.Common.DbException or TimeoutException
            || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return [];
        }
    }

    public async Task<IReadOnlyList<ActiveVendorCatalogItem>> ListActiveVendorsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            Result<IReadOnlyList<PricingActiveVendor>> result = await pricing.ListActiveVendorsAsync(cancellationToken);
            return result.IsSuccess
                ? [.. result.Value.Select(row => new ActiveVendorCatalogItem(row.Id, row.Name, row.ImagePath))]
                : [];
        }
        catch (Exception exception) when (exception is System.Data.Common.DbException or TimeoutException
            || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return [];
        }
    }
}
