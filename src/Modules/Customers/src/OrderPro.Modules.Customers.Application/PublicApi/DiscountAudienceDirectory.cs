using OrderPro.BuildingBlocks.Application.Composition;
using System.Text.Json;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Customers.Application.Customers.Queries.DiscountAudienceDirectory;

namespace OrderPro.Modules.Customers.Application.PublicApi;

[ModulePublicApi(typeof(IDiscountAudienceDirectory))]
internal sealed class DiscountAudienceDirectory(ISender sender) : IDiscountAudienceDirectory
{
    public async Task<IReadOnlyDictionary<Guid, int>> CountAsync(
        IReadOnlyCollection<DiscountScope> scopes, string? exactCode, CancellationToken cancellationToken)
    {
        if (scopes.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        // Keep small lookups on indexed seeks. A page may mix direct and grouped plans.
        const int bulkThreshold = 50_000;
        static bool IsDirect(DiscountScope scope) =>
            scope.Customers.Length > 0 && scope.Vendors.Length == 1 &&
            scope.Groups.Length == 0 && scope.StoreGroups.Length == 0;

        bool bulk = exactCode is null && scopes.Where(IsDirect).Sum(s => (long)s.Customers.Length) >= bulkThreshold;
        Dictionary<Guid, int> counts = [];
        foreach (IGrouping<bool, DiscountScope> batch in scopes.GroupBy(scope => bulk && IsDirect(scope)))
        {
            Result<IReadOnlyList<AudienceDirectoryRow>> result = await sender.Send(new AudienceDirectoryQuery(
                JsonSerializer.Serialize(batch), exactCode, "", 0, 0, DirectVendorCount: batch.Key), cancellationToken);
            foreach (AudienceDirectoryRow row in result.Value)
            {
                counts.Add(row.Id, row.Total);
            }
        }

        return counts;
    }

    public async Task<IReadOnlyList<AudienceMember>> SearchAsync(
        DiscountScope scope, string? exactCode, string search, int offset, int limit, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AudienceDirectoryRow>> result = await sender.Send(new AudienceDirectoryQuery(
            JsonSerializer.Serialize(new[] { scope }), exactCode, search, offset, limit), cancellationToken);
        return result.Value.Select(x => new AudienceMember(x.Id, x.Code, x.Name)).ToList();
    }
}
