using System.Text.Json;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Customers.Application.Customers.Queries.DiscountAudienceDirectory;

namespace OrderPro.Modules.Customers.Infrastructure.PublicApi;

internal sealed class DiscountAudienceDirectory(ISender sender) : IDiscountAudienceDirectory
{
    public async Task<IReadOnlyDictionary<Guid, int>> CountAsync(
        IReadOnlyCollection<DiscountScope> scopes, string? exactCode, CancellationToken cancellationToken)
    {
        if (scopes.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        Result<IReadOnlyList<AudienceDirectoryRow>> result = await sender.Send(new AudienceDirectoryQuery(
            JsonSerializer.Serialize(scopes), exactCode, "", 0, 0), cancellationToken);
        return result.Value.ToDictionary(x => x.Id, x => x.Total);
    }

    public async Task<IReadOnlyList<AudienceMember>> SearchAsync(
        DiscountScope scope, string? exactCode, string search, int offset, int limit, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AudienceDirectoryRow>> result = await sender.Send(new AudienceDirectoryQuery(
            JsonSerializer.Serialize(new[] { scope }), exactCode, search, offset, limit), cancellationToken);
        return result.Value.Select(x => new AudienceMember(x.Id, x.Code, x.Name)).ToList();
    }
}
