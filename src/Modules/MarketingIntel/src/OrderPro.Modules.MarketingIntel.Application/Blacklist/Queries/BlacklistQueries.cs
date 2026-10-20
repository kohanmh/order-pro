using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;

public sealed record ListedBlacklist(Guid Id, Guid? UserId, string Destination, string Reason, bool IsActive);
public sealed record ListBlacklistQuery : IQuery<IReadOnlyList<ListedBlacklist>>;

internal sealed class ListBlacklistQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListBlacklistQuery, IReadOnlyList<ListedBlacklist>>
{
    public async Task<Result<IReadOnlyList<ListedBlacklist>>> Handle(ListBlacklistQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<BlacklistEntry> rows = await store.ListBlacklistAsync(cancellationToken);
        return rows.Select(item => new ListedBlacklist(item.Id, item.UserId, item.Destination, item.Reason, item.IsActive)).ToArray();
    }
}
