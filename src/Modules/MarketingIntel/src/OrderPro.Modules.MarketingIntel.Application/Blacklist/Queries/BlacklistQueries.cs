using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;

public sealed record ListBlacklistQuery : IQuery<IReadOnlyList<ListedBlacklist>>;
