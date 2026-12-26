using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Stores;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;

internal sealed class GetMyStoresQueryHandler(IDbConnectionFactory dbConnectionFactory, IPricingApi pricing)
    : IQueryHandler<GetMyStoresQuery, IReadOnlyList<MyStoreResponse>>
{
    public async Task<Result<IReadOnlyList<MyStoreResponse>>> Handle(
        GetMyStoresQuery request,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT s.Id, s.Name, s.Address, s.PostalCode, s.IsActive, s.Latitude, s.Longitude, s.InitialCoverage
            FROM [customers].Stores AS s
            WHERE s.CustomerId = @CustomerId
              AND EXISTS (
                  SELECT 1
                  FROM [customers].CustomerMemberships AS m
                  INNER JOIN [customers].Customers AS c ON c.Id = m.CustomerId
                  WHERE m.CustomerId = s.CustomerId AND m.UserId = @UserId
                    AND c.IsActive = 1 AND c.IsDeleted = 0)
              AND (
                  NOT EXISTS (SELECT 1 FROM [customers].StoreAccessGrants AS g
                              WHERE g.CustomerId = s.CustomerId AND g.UserId = @UserId)
                  OR EXISTS (SELECT 1 FROM [customers].StoreAccessGrants AS g
                             WHERE g.CustomerId = s.CustomerId AND g.StoreId = s.Id AND g.UserId = @UserId))
            ORDER BY s.IsActive DESC, s.Name, s.Id;
            """;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        List<StoreListRow> stores = (await connection.QueryAsync<StoreListRow>(
            new CommandDefinition(sql, new { request.UserId, request.CustomerId }, cancellationToken: cancellationToken))).AsList();

        if (stores.Count == 0)
        {
            return Array.Empty<MyStoreResponse>();
        }

        const string linkSql = """
            SELECT m.StoreId, m.VendorId, m.VendorBranchId
            FROM [customers].StoreVendorBranches AS m
            INNER JOIN [customers].Stores AS s ON s.Id = m.StoreId
            WHERE s.CustomerId = @CustomerId;
            """;
        List<StoreBranchRow> links = (await connection.QueryAsync<StoreBranchRow>(new CommandDefinition(
            linkSql, new { request.CustomerId }, cancellationToken: cancellationToken))).AsList();
        HashSet<Guid> visibleStores = [.. stores.Select(store => store.Id)];
        ILookup<Guid, StoreBranchRow> visibleLinks = links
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

        List<MyStoreResponse> items = stores.ConvertAll(store => new MyStoreResponse(
            store.Id, store.Name, store.Address, store.PostalCode, store.IsActive, store.Latitude, store.Longitude)
        {
            CurrentBranches = [.. visibleLinks[store.Id]
                .Select(link => directory.TryGetValue(link.VendorBranchId, out PricingVendorBranchLookup? branch)
                    && branch.VendorId == link.VendorId ? branch : null)
                .OfType<PricingVendorBranchLookup>()
                .OrderBy(link => link.VendorName)
                .Select(link => new MyStoreBranch(link.Id, link.Name, link.VendorName, link.IsActive))],
            Coverage = StoreCoverage.Read(store.InitialCoverage)
        });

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

    private sealed record StoreListRow(
        Guid Id, string Name, string Address, string PostalCode, bool IsActive,
        decimal? Latitude, decimal? Longitude, string? InitialCoverage);

    private sealed record StoreBranchRow(Guid StoreId, Guid VendorId, Guid VendorBranchId);
}
