using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Stores.Coverage;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Customers.Application.Stores.Queries;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;

internal sealed class GetMyStoresQueryHandler(IStoreQueryRepository repository, IPricingVendorDirectoryApi pricing)
    : IQueryHandler<GetMyStoresQuery, IReadOnlyList<MyStoreResponse>>
{
    public async Task<Result<IReadOnlyList<MyStoreResponse>>> Handle(
        GetMyStoresQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<MyStoreRow> stores = await repository.GetMyStoresAsync(request.UserId, request.CustomerId, cancellationToken);

        if (stores.Count == 0)
        {
            return Array.Empty<MyStoreResponse>();
        }

        IReadOnlyList<MyStoreBranchLinkRow> links = await repository.GetMyStoreBranchLinksAsync(request.CustomerId, cancellationToken);
        HashSet<Guid> visibleStores = [.. stores.Select(store => store.Id)];
        ILookup<Guid, MyStoreBranchLinkRow> visibleLinks = links
            .Where(link => visibleStores.Contains(link.StoreId))
            .ToLookup(link => link.StoreId);
        var directory = new Dictionary<Guid, PricingVendorBranchLookup>();
        foreach (Guid[] batch in visibleLinks.SelectMany(group => group.Select(link => link.VendorBranchId)).Distinct().Chunk(500))
        {
            foreach (PricingVendorBranchLookup item in await pricing.LookupVendorBranchesAsync(batch, cancellationToken))
            {
                directory[item.Id] = item;
            }
        }

        var items = stores.Select(store => new MyStoreResponse(
            store.Id, store.Name, store.Address, store.PostalCode, store.IsActive, store.Latitude, store.Longitude)
        {
            CurrentBranches = [.. visibleLinks[store.Id]
                .Select(link => directory.TryGetValue(link.VendorBranchId, out PricingVendorBranchLookup? branch)
                    && branch.VendorId == link.VendorId ? branch : null)
                .OfType<PricingVendorBranchLookup>()
                .OrderBy(link => link.VendorName)
                .Select(link => new MyStoreBranch(link.Id, link.Name, link.VendorName, link.IsActive))],
            Coverage = StoreCoverage.Read(store.InitialCoverage)
        }).ToList();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return items;
        }

        return items
            .Where(store =>
                store.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || store.Address.Contains(term, StringComparison.OrdinalIgnoreCase)
                || store.PostalCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || store.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || store.CurrentBranches.Any(branch =>
                    branch.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || branch.VendorName.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }
}
