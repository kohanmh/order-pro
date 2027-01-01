using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class CatalogProductClient(ICatalogLookupApi catalog, IHttpContextAccessor context) : ICatalogProductClient
{
    private bool Authorized => context.HttpContext is { User.Identity.IsAuthenticated: true } request
            && request.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlySet<Guid>> FindExistingProductIdsAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<Guid, string> names = await GetProductNamesAsync([.. productIds], cancellationToken);
        return names.Keys.ToHashSet();
    }

    public async Task<Result<IReadOnlySet<Guid>>> LookupExistingProductIdsAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlySet<Guid>>(new HashSet<Guid>());
        }
        if (!Authorized)
        {
            return Result.Failure<IReadOnlySet<Guid>>(SalesAiErrors.ProductLookupUnknown);
        }
        Result<IReadOnlyList<CatalogLookupProduct>> result = await catalog.LookupProductDetailsAsync(ids, cancellationToken);
        return result.IsSuccess
            ? Result.Success<IReadOnlySet<Guid>>(result.Value.Select(item => item.Id).Where(id => id != Guid.Empty).ToHashSet())
            : Result.Failure<IReadOnlySet<Guid>>(SalesAiErrors.ProductLookupUnknown);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(
        IReadOnlyList<Guid> productIds, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || !Authorized)
        {
            return new Dictionary<Guid, string>();
        }

        Result<IReadOnlyList<CatalogLookupProduct>> result = await catalog.LookupProductDetailsAsync(ids, cancellationToken);
        return result.IsFailure ? new Dictionary<Guid, string>() : result.Value.Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id).ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
    }
}